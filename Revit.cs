using Autodesk.Revit.DB;
using Duende.IdentityModel.Client;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ConduitHandler
{
    public class ConduitRun
    {
        public string RunId { get; private set; }
        public List<ElementId> ConnectedElementIds { get; private set; }
        public string ConduitSize { get; set; }
        public double TotalLengthMeters { get; private set; }  // Changed property name to be explicit
        public string DrofusTag { get; set; }        // New property
        public int DrofusOccId { get; set; }      // New property
        public int ElementCount => ConnectedElementIds.Count;
        public int DrofusItemId { get; set; } // Changed from string to int
        public bool IsChecked { get; set; } // New property
        public string StatusCode { get; set; } // New property
        public string AreaCode { get; set; } // New property
        public string EnterpriseId { get; set; } // New property

        public string LocationStart { get; set; } // Optional: Start position of the run
        public string LocationEnd { get; set; }   // Optional: End position of the run

        public ConduitRun()
        {
            RunId = Guid.NewGuid().ToString();
            ConnectedElementIds = new List<ElementId>();
            ConduitSize = "0.0";
            TotalLengthMeters = 0.0;
            DrofusTag = "No tag";       // Initialize with default value
            DrofusOccId = 0;      // Initialize with default value
            DrofusItemId = 0; // Use -1 or 0 to indicate "not set"
            IsChecked = false; // Initialize as unchecked
            StatusCode = "Not set"; // Initialize with default value
            AreaCode = "Not set"; // Initialize with default value
            EnterpriseId = "Not set"; // Initialize with default value
            LocationStart = "Unknown";
            LocationEnd = "Unknown";
        }

        public void AddElement(Element element)
        {
            ConnectedElementIds.Add(element.Id);

            if (element is MEPCurve mepCurve)
            {
                var curve = (element.Location as LocationCurve)?.Curve;
                if (curve != null)
                {
                    double lengthInMeters = UnitUtils.ConvertFromInternalUnits(curve.Length, UnitTypeId.Meters);
                    TotalLengthMeters += Math.Round(lengthInMeters, 2);
                }
            }
            else if (element is FamilyInstance fitting)
            {
                // Try to estimate length for elbows based on bend radius and angle
                string familyName = fitting.Symbol.FamilyName.ToLower();

                var connectors = fitting.MEPModel?.ConnectorManager?.Connectors?.Cast<Connector>().ToList();
                if (connectors != null && connectors.Count == 2 && familyName.Contains("elbow"))
                {
                    // Get bend radius (fallback to 0.05m if not found)
                    double bendRadius = 0.05;
                    var radiusParam = fitting.LookupParameter("Bend Radius");
                    if (radiusParam != null && radiusParam.StorageType == StorageType.Double)
                        bendRadius = UnitUtils.ConvertFromInternalUnits(radiusParam.AsDouble(), UnitTypeId.Meters);

                    // Get vectors for connectors
                    var v1 = connectors[0].CoordinateSystem.BasisZ;
                    var v2 = connectors[1].CoordinateSystem.BasisZ;
                    double angle = v1.AngleTo(v2); // in radians

                    // Arc length for the elbow
                    double arcLength = bendRadius * angle;
                    TotalLengthMeters += Math.Round(arcLength, 2);
                }
                else
                {
                    // For tees, couplings, or unknowns, use a fixed guess
                    double fittingLength = 0.05; // Default 5cm
                    if (familyName.Contains("tee"))
                        fittingLength = 0.08;
                    else if (familyName.Contains("coupling"))
                        fittingLength = 0.03;

                    TotalLengthMeters += fittingLength;
                }
            }
        }
    }

    public class RevitConduits
    {
        private static readonly string RUN_ID_PARAM = AssistantArgs.UserArgsRevitParamGuid;

        //Properties:
        public string ConduitDimension { get; set; }
        public int ConduitOccId { get; set; }
        public string ConduitTag { get; set; }

        public RevitConduits(string dimension, int occId, string tag)
        {
            ConduitDimension = dimension;
            ConduitOccId = occId;
            ConduitTag = tag;
        }
        public static List<RevitConduits> ConduitCollector(Document doc)
        {
            var conduitList = new List<RevitConduits>();

            var collector = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Conduit)
                .WhereElementIsNotElementType();

            foreach (Element elem in collector)
            {
                if (elem is Conduit conduit)
                {
                    var diamParam = conduit.get_Parameter(BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM);
                    string dimension = diamParam != null ?
                        UnitUtils.ConvertFromInternalUnits(diamParam.AsDouble(), UnitTypeId.Millimeters).ToString("0.##") :
                        "0.0";

                    var param = conduit.LookupParameter(AssistantArgs.UserArgsDrofusId);
                    int occId = 0;

                    if (param != null)
                    {
                        if (param.StorageType == StorageType.Integer)
                        {
                            occId = param.AsInteger();
                        }
                        else if (param.StorageType == StorageType.String)
                        {
                            var strVal = param.AsString();
                            if (!string.IsNullOrWhiteSpace(strVal))
                            {
                                int.TryParse(strVal, out occId);
                            }
                        }
                        // Optionally handle other storage types if needed
                    }

                    string tag = conduit.LookupParameter(AssistantArgs.UserArgsDrofusTag)?.AsString() ?? "";

                    conduitList.Add(new RevitConduits(dimension, occId, tag));
                }
            }

            return conduitList;
        }

        public static List<ConduitRun> GetConduitRuns(Document doc)
        {
            var conduitRuns = new List<ConduitRun>();
            var processedElements = new HashSet<ElementId>();

            using (Transaction trans = new Transaction(doc, "Write Conduit Run GUIDs"))
            {
                trans.Start();

                var allConduits = new FilteredElementCollector(doc)
                    .OfCategory(BuiltInCategory.OST_Conduit)
                    .WhereElementIsNotElementType()
                    .ToElements();

                foreach (Element elem in allConduits)
                {
                    if (processedElements.Contains(elem.Id)) continue;

                    var conduitRun = new ConduitRun();
                    TraceConduitRun(elem, conduitRun, processedElements);

                    if (conduitRun.ElementCount > 0)
                    {
                        // Write the GUID to each element in the run
                        foreach (ElementId id in conduitRun.ConnectedElementIds)
                        {
                            Element element = doc.GetElement(id);
                            element.LookupParameter(RUN_ID_PARAM)?.Set(conduitRun.RunId);
                        }

                        // Get properties from first conduit in the run
                        if (elem is Conduit firstConduit)
                        {
                            var diamParam = firstConduit.get_Parameter(BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM);
                            conduitRun.ConduitSize = diamParam != null ?
                                UnitUtils.ConvertFromInternalUnits(diamParam.AsDouble(), UnitTypeId.Millimeters).ToString("0.##") :
                                "0.0";

                            // Add dRofus properties
                            conduitRun.DrofusTag = firstConduit.LookupParameter(AssistantArgs.UserArgsDrofusTag)?.AsString() ?? "No tag";
                            conduitRun.DrofusOccId = firstConduit.LookupParameter(AssistantArgs.UserArgsDrofusId)?.AsInteger() ?? 0;

                            // Extract new properties
                            conduitRun.StatusCode = firstConduit.LookupParameter(AssistantArgs.UserArgsStatusCode)?.AsString() ?? "Not set";
                            conduitRun.AreaCode = firstConduit.LookupParameter(AssistantArgs.UserArgsAreaCode)?.AsString() ?? "Not set";
                            conduitRun.EnterpriseId = firstConduit.LookupParameter(AssistantArgs.UserArgsEnterpriseId)?.AsString() ?? "Not set";
                        }

                        // Get majority value for each property from all elements in the run
                        var statusCodes = conduitRun.ConnectedElementIds
                            .Select(id => doc.GetElement(id)?.LookupParameter(AssistantArgs.UserArgsStatusCode)?.AsString() ?? "Not set");
                        conduitRun.StatusCode = statusCodes
                            .GroupBy(x => x)
                            .OrderByDescending(g => g.Count())
                            .First().Key;

                        var areaCodes = conduitRun.ConnectedElementIds
                            .Select(id => doc.GetElement(id)?.LookupParameter(AssistantArgs.UserArgsAreaCode)?.AsString() ?? "Not set");
                        conduitRun.AreaCode = areaCodes
                            .GroupBy(x => x)
                            .OrderByDescending(g => g.Count())
                            .First().Key;

                        var enterpriseIds = conduitRun.ConnectedElementIds
                            .Select(id => doc.GetElement(id)?.LookupParameter(AssistantArgs.UserArgsEnterpriseId)?.AsString() ?? "Not set");
                        conduitRun.EnterpriseId = enterpriseIds
                            .GroupBy(x => x)
                            .OrderByDescending(g => g.Count())
                            .First().Key;

                        // Get majority value for LocationStart from all elements in the run
                        var locationStarts = conduitRun.ConnectedElementIds
                            .Select(id => doc.GetElement(id)?.LookupParameter(AssistantArgs.UserArgsStartLocation)?.AsString() ?? "Unknown");
                        conduitRun.LocationStart = locationStarts
                            .GroupBy(x => x)
                            .OrderByDescending(g => g.Count())
                            .First().Key;

                        // Get majority value for LocationEnd from all elements in the run
                        var locationEnds = conduitRun.ConnectedElementIds
                            .Select(id => doc.GetElement(id)?.LookupParameter(AssistantArgs.UserArgsEndLocation)?.AsString() ?? "Unknown");
                        conduitRun.LocationEnd = locationEnds
                            .GroupBy(x => x)
                            .OrderByDescending(g => g.Count())
                            .First().Key;

                        // Set IsChecked based on the checkbox parameter
                        conduitRun.IsChecked = conduitRun.ConnectedElementIds
                            .Select(id => doc.GetElement(id))
                            .Any(element =>
                                element.LookupParameter(AssistantArgs.UserArgsCheckbox)?.AsInteger() == 1);

                        conduitRuns.Add(conduitRun);
                    }
                }

                trans.Commit();
            }

            return conduitRuns;
        }

        private static void TraceConduitRun(Element element, ConduitRun conduitRun, HashSet<ElementId> processedElements)
        {
            if (processedElements.Contains(element.Id)) return;

            // Only add conduits and conduit fittings
            if (element is Conduit ||
                (element is FamilyInstance fi && fi.Category.Id.Value == (int)BuiltInCategory.OST_ConduitFitting))
            {
                conduitRun.AddElement(element);
                processedElements.Add(element.Id);
            }
            else
            {
                // Skip cable trays and other elements
                return;
            }

            // Get connectors based on element type
            IList<Connector>? elementConnectors = null;
            if (element is MEPCurve mepCurve)
            {
                elementConnectors = mepCurve.ConnectorManager?.Connectors?.Cast<Connector>().ToList();
            }
            else if (element is FamilyInstance familyInstance)
            {
                elementConnectors = familyInstance.MEPModel?.ConnectorManager?.Connectors?.Cast<Connector>().ToList();
            }

            if (elementConnectors == null) return;

            foreach (Connector conn in elementConnectors)
            {
                foreach (Connector ref_conn in conn.AllRefs)
                {
                    var connected = ref_conn.Owner;
                    // Only recurse into conduits and conduit fittings
                    if (connected is Conduit ||
                        (connected is FamilyInstance fi2 && fi2.Category.Id.Value == (int)BuiltInCategory.OST_ConduitFitting))
                    {
                        TraceConduitRun(connected, conduitRun, processedElements);
                    }
                }
            }
        }

        public static void AssignDrofusItemIds(
            List<ConduitRun> conduitRuns,
            Dictionary<string, string> conduitSizeToItemIdDict)
        {
            foreach (var run in conduitRuns)
            {
                if (run.ConduitSize != null && conduitSizeToItemIdDict.TryGetValue(run.ConduitSize, out var itemIdStr))
                {
                    if (int.TryParse(itemIdStr, out int itemId))
                    {
                        run.DrofusItemId = itemId;
                    }
                    else
                    {
                        run.DrofusItemId = 0;
                    }
                }
                else
                {
                    run.DrofusItemId = 0;
                }
            }
        }

        public static void WriteRunMetadataToRevit(Document doc, List<ConduitRun> conduitRuns, string drofusOccIdParam, string drofusTagParam)
        {
            using (Transaction trans = new Transaction(doc, "Write Conduit Run Metadata"))
            {
                trans.Start();

                foreach (var run in conduitRuns)
                {
                    foreach (var elemId in run.ConnectedElementIds)
                    {
                        var element = doc.GetElement(elemId);
                        if (!(element is Conduit)) continue; // Skip non-conduits

                        // Now safe to access conduit parameters
                        var drofusOccIdElem = element.LookupParameter(drofusOccIdParam);
                        if (drofusOccIdElem != null)
                        {
                            if (drofusOccIdElem.StorageType == StorageType.Integer)
                                drofusOccIdElem.Set(run.DrofusOccId);
                            else if (drofusOccIdElem.StorageType == StorageType.String)
                                drofusOccIdElem.Set(run.DrofusOccId.ToString());
                        }

                        // Write DrofusTag (as string)
                        var drofusTagElem = element.LookupParameter(drofusTagParam);
                        if (drofusTagElem != null && run.DrofusTag != null)
                            drofusTagElem.Set(run.DrofusTag);
                    }
                }

                trans.Commit();
            }
        }

        public static bool ParameterChecker(Document document)
        {
            // Categories to check
            var categoriesToCheck = new[]
            {
                BuiltInCategory.OST_Conduit,
                BuiltInCategory.OST_ConduitFitting
            };

            // Parameters to check
            var paramNames = new[]
            {
                AssistantArgs.UserArgsDrofusTag,
                AssistantArgs.UserArgsDrofusId,
                AssistantArgs.UserArgsRevitParamGuid,
                AssistantArgs.UserArgsCheckbox,
                AssistantArgs.UserArgsAreaCode,
                AssistantArgs.UserArgsStatusCode,
                AssistantArgs.UserArgsEnterpriseId,
                AssistantArgs.UserArgsStartLocation,
                AssistantArgs.UserArgsEndLocation
            };

            BindingMap bindingMap = document.ParameterBindings;
            DefinitionBindingMapIterator it = bindingMap.ForwardIterator();

            foreach (string paramName in paramNames)
            {
                bool foundForAllCategories = true;

                foreach (BuiltInCategory bic in categoriesToCheck)
                {
                    bool foundForCategory = false;
                    it.Reset();

                    while (it.MoveNext())
                    {
                        Definition definition = it.Key;
                        if (definition.Name == paramName)
                        {
                            ElementBinding? binding = it.Current as ElementBinding;
                            if (binding != null)
                            {
                                foreach (Category cat in binding.Categories)
                                {
                                    if (cat.Id.Value == (int)BuiltInCategory.OST_Conduit)
                                    {
                                        foundForCategory = true;
                                        break;
                                    }
                                }
                            }
                        }
                        if (foundForCategory) break;
                    }

                    if (!foundForCategory)
                    {
                        foundForAllCategories = false;
                        break;
                    }
                }

                if (!foundForAllCategories)
                    return false;
            }

            return true;
        }
    }
}