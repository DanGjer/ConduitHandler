using System.Globalization;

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

        // Additional properties for flexible user-defined parameters
        public string AdditionalProp1 { get; set; } = "";
        public string AdditionalProp2 { get; set; } = "";
        public string AdditionalProp3 { get; set; } = "";
        public string AdditionalProp4 { get; set; } = "";
        public string AdditionalStatusProp1 { get; set; } = "";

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
        private static readonly string RUN_ID_PARAM = AssistantArgs.UserArgsRevitParameters["RevitRunGuid"];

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

                    var param = conduit.LookupParameter(AssistantArgs.UserArgsRevitParameters["RevitDrofusId"]);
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

                    string tag = conduit.LookupParameter(AssistantArgs.UserArgsRevitParameters["RevitTag"])?.AsString() ?? "";

                    conduitList.Add(new RevitConduits(dimension, occId, tag));
                }
            }

            return conduitList;
        }

        private static string GetMajorityParameterValue(List<ElementId> elementIds, Document doc, string parameterKey)
        {
            // Check if the parameter is configured
            if (!AssistantArgs.UserArgsRevitParameters.ContainsKey(parameterKey) || 
                string.IsNullOrEmpty(AssistantArgs.UserArgsRevitParameters[parameterKey]))
            {
                return "";
            }

            var parameterName = AssistantArgs.UserArgsRevitParameters[parameterKey];
            var parameterValues = new List<string>();

            foreach (var elementId in elementIds)
            {
                var element = doc.GetElement(elementId);
                var param = element?.LookupParameter(parameterName);
                if (param != null)
                {
                    string paramValue = "";
                    switch (param.StorageType)
                    {
                        case StorageType.String:
                            paramValue = param.AsString() ?? "";
                            break;
                        case StorageType.Integer:
                            paramValue = param.AsInteger().ToString();
                            break;
                        case StorageType.Double:
                            paramValue = param.AsDouble().ToString(CultureInfo.InvariantCulture);
                            break;
                        case StorageType.ElementId:
                            paramValue = param.AsElementId().ToString();
                            break;
                    }

                    if (!string.IsNullOrEmpty(paramValue))
                    {
                        parameterValues.Add(paramValue);
                    }
                }
            }

            // Return majority value or empty string
            return parameterValues.Any() ? 
                parameterValues.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key : 
                "";
        }

        public static List<ConduitRun> GetConduitRuns(Document document, CancellationToken cancellationToken)
        {
            var conduitRuns = new List<ConduitRun>();
            var processedElements = new HashSet<ElementId>();

            using (Transaction trans = new Transaction(document, "Write Conduit Run GUIDs"))
            {
                trans.Start();

                var allConduits = new FilteredElementCollector(document)
                    .OfCategory(BuiltInCategory.OST_Conduit)
                    .WhereElementIsNotElementType()
                    .ToElements();

                foreach (Element elem in allConduits)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (processedElements.Contains(elem.Id)) continue;

                    var conduitRun = new ConduitRun();
                    TraceConduitRun(elem, conduitRun, processedElements);

                    if (conduitRun.ElementCount > 0)
                    {
                        // Write the GUID to each element in the run
                        foreach (ElementId id in conduitRun.ConnectedElementIds)
                        {
                            Element element = document.GetElement(id);
                            element.LookupParameter(RUN_ID_PARAM)?.Set(conduitRun.RunId);
                        }

                        // Get properties from first conduit in the run
                        if (elem is Conduit firstConduit)
                        {
                            var diamParam = firstConduit.get_Parameter(BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM);
                            conduitRun.ConduitSize = diamParam != null ?
                                UnitUtils.ConvertFromInternalUnits(diamParam.AsDouble(), UnitTypeId.Millimeters).ToString("0.##") :
                                "0.0";

                            // Add dRofus properties using majority values from all elements in the run
                            var tagValues = conduitRun.ConnectedElementIds
                                .Select(id => document.GetElement(id)?.LookupParameter(AssistantArgs.UserArgsRevitParameters["RevitTag"])?.AsString())
                                .Where(val => !string.IsNullOrEmpty(val))
                                .Cast<string>()
                                .ToList();
                            conduitRun.DrofusTag = tagValues.Any() ? 
                                tagValues.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key : 
                                "No tag";

                            var idValues = conduitRun.ConnectedElementIds
                                .Select(id => document.GetElement(id)?.LookupParameter(AssistantArgs.UserArgsRevitParameters["RevitDrofusId"])?.AsInteger())
                                .Where(val => val.HasValue && val.Value != 0)
                                .Select(val => val!.Value)
                                .ToList();
                            conduitRun.DrofusOccId = idValues.Any() ? 
                                idValues.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key : 
                                0;

                            // Extract additional properties using majority values
                            conduitRun.AdditionalProp1 = GetMajorityParameterValue(conduitRun.ConnectedElementIds, document, "RevitAdditionalProp1");
                            conduitRun.AdditionalProp2 = GetMajorityParameterValue(conduitRun.ConnectedElementIds, document, "RevitAdditionalProp2");
                            conduitRun.AdditionalProp3 = GetMajorityParameterValue(conduitRun.ConnectedElementIds, document, "RevitAdditionalProp3");
                            conduitRun.AdditionalProp4 = GetMajorityParameterValue(conduitRun.ConnectedElementIds, document, "RevitAdditionalProp4");
                            conduitRun.AdditionalStatusProp1 = GetMajorityParameterValue(conduitRun.ConnectedElementIds, document, "RevitAdditionalStatusProp1");
                        }

                        // Set IsChecked based on the checkbox parameter
                        conduitRun.IsChecked = conduitRun.ConnectedElementIds
                            .Select(id => document.GetElement(id))
                            .Any(element =>
                                element.LookupParameter(AssistantArgs.UserArgsRevitParameters["RevitCheckbox"])?.AsInteger() == 1);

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

        public static void WriteRunTagsToRevit(Document doc, List<ConduitRun> conduitRuns, string drofusTagParam)
        {
            using (Transaction trans = new Transaction(doc, "Write Conduit Run Tags"))
            {
                trans.Start();

                foreach (var run in conduitRuns)
                {
                    foreach (var elemId in run.ConnectedElementIds)
                    {
                        var element = doc.GetElement(elemId);
                        if (!(element is Conduit)) continue; // Skip non-conduits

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

            // Parameters to check - only system-required parameters that are configured
            var paramNames = new[]
            {
                AssistantArgs.UserArgsRevitParameters["RevitTag"],
                AssistantArgs.UserArgsRevitParameters["RevitDrofusId"],
                AssistantArgs.UserArgsRevitParameters["RevitRunGuid"],
                AssistantArgs.UserArgsRevitParameters["RevitCheckbox"],
                AssistantArgs.UserArgsRevitParameters["RevitAdditionalProp1"],
                AssistantArgs.UserArgsRevitParameters["RevitAdditionalProp2"],
                AssistantArgs.UserArgsRevitParameters["RevitAdditionalProp3"],
                AssistantArgs.UserArgsRevitParameters["RevitAdditionalProp4"],
                AssistantArgs.UserArgsRevitParameters["RevitAdditionalStatusProp1"]
            }.Where(param => !string.IsNullOrEmpty(param)).ToArray();

            // If no parameters are configured, return true to allow the operation
            if (!paramNames.Any())
                return true;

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