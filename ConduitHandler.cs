using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using dRofusClient;
using dRofusClient.Occurrences;
using dRofusClient.Options;
using dRofusClient.Systems;

namespace ConduitHandler;

public class ConduitHandlerCommand : IRevitExtension<AssistantArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, AssistantArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;
        var uidoc = context.UIApplication.ActiveUIDocument;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open");

        if (!RevitConduits.ParameterChecker(document))
            return Result.Text.Failed("Required parameters are not present in the current model");


        var connection = dRofusConnectionArgs.Create(
        baseUrl: "https://api-no.drofus.com/api/",
        database: "cowi-teknisk-utvikling",
        projectId: "01",
        username: "dbgj@cowi.com",
        password: "Butterfly6302");

        var client = new dRofusClientFactory().Create(connection);

        var queryOccurrence = Query.List().Select("classification_number");
        var queryOccurences = Query.List().Select("Id");

        var listOfOccurrences = client.GetOccurrences(queryOccurences);

        var conduitRuns = RevitConduits.GetConduitRuns(document);

        int existingCount = 0;
        int createdCount = 0;
        int updatedCount = 0;

        // Build a HashSet of all dRofus occurrence IDs for fast lookup
        var existingDrofusIds = new HashSet<int>(listOfOccurrences.Select(o => o.Id ?? 0));

        // Filter out runs that already have a dRofus occurrence ID in Revit
        var filteredConduitRuns = new List<ConduitRun>();
        var existingConduitRuns = new List<ConduitRun>(); // Add this before your loop

        foreach (var run in conduitRuns)
        {
            bool hasExistingId = false;
            foreach (var elemId in run.ConnectedElementIds)
            {
                var element = document.GetElement(elemId);
                var param = element.LookupParameter(AssistantArgs.UserArgsDrofusId);
                if (param == null)
                {
                    throw new InvalidOperationException(
                        $"Parameter '{AssistantArgs.UserArgsDrofusId}' not found on element {element.Id}.");
                }

                int occId = 0;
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

                if (occId != 0 && existingDrofusIds.Contains(occId))
                {
                    run.DrofusOccId = occId; // <-- Add this line!
                    hasExistingId = true;
                    existingCount++;
                    existingConduitRuns.Add(run);
                    break;
                }
            }
            if (!hasExistingId)
                filteredConduitRuns.Add(run);
        }

        filteredConduitRuns = filteredConduitRuns.Where(run => run.IsChecked).ToList();

        // Use filteredConduitRuns instead of conduitRuns in the rest of your logic
        RevitConduits.AssignDrofusItemIds(filteredConduitRuns, args.UserArgsConduitSizes);
        var conduitRunsWithNoId = new List<ConduitRun>();
        foreach (var run in filteredConduitRuns)
        {
            if (run.DrofusItemId == 0)
            {
                conduitRunsWithNoId.Add(run);
            }
        }

        foreach (var run in filteredConduitRuns)
        {
            if (run.DrofusItemId != 0)
            {
                var tempItem = client.GetItem(run.DrofusItemId);
                var occ = CreateOccurence.Of(tempItem) with
                {
                    Quantity = run.ElementCount,
                };
                occ.Set(args.UserArgsDrofusLengthParam, run.TotalLengthMeters);
                occ.Set(args.UserArgsDrofusModelName, document.ProjectInformation.LookupParameter("model_name_drofus")?.AsString() ?? "No model name parameter found");
                occ.Set(args.UserArgsDrofusAreaCode, run.AreaCode);
                occ.Set(args.UserArgsDrofusStartLocation, run.LocationStart);
                occ.Set(args.UserArgsDrofusEndLocation, run.LocationEnd);
                occ.Set(args.UserArgsDrofusEntCode, run.EnterpriseId);
                if (run.StatusCode != "Not set")
                {
                    occ.Set(args.UserArgsDrofusStatusCode, run.StatusCode);
                }
                else
                {
                    continue;
                }

                var createdOccurrence = client.CreateOccurrence(occ);
                createdCount++;

                var createdOccurrenceRead = client.GetOccurrence(createdOccurrence.Id ?? 0, queryOccurrence);
                run.DrofusOccId = createdOccurrenceRead.Id ?? 0;
                run.DrofusTag = createdOccurrenceRead.ClassificationNumber ?? "";
            }
        }

        RevitConduits.WriteRunMetadataToRevit(document, filteredConduitRuns, AssistantArgs.UserArgsDrofusId, AssistantArgs.UserArgsDrofusTag);

        foreach (var run in existingConduitRuns)
        {
            if (existingDrofusIds.Contains(run.DrofusOccId))
            {
                var queryExistingOccurrence = Query.List().Select("classification_number");
                var existingOccurrenceRead = client.GetOccurrence(run.DrofusOccId, queryExistingOccurrence);
                if (existingOccurrenceRead != null)
                {
                    existingOccurrenceRead.Set(args.UserArgsDrofusLengthParam, run.TotalLengthMeters);
                    existingOccurrenceRead.Set(args.UserArgsDrofusModelName, document.ProjectInformation.LookupParameter("model_name_drofus")?.AsString() ?? "No model name parameter found");
                    existingOccurrenceRead.Set(args.UserArgsDrofusAreaCode, run.AreaCode);
                    existingOccurrenceRead.Set(args.UserArgsDrofusStartLocation, run.LocationStart);
                    existingOccurrenceRead.Set(args.UserArgsDrofusEndLocation, run.LocationEnd);
                    existingOccurrenceRead.Set(args.UserArgsDrofusEntCode, run.EnterpriseId);
                    if (run.StatusCode != "Not set")
                    {
                        existingOccurrenceRead.Set(args.UserArgsDrofusStatusCode, run.StatusCode);
                    }
                    else
                    {
                        continue;
                    }
                    client.UpdateOccurrence(existingOccurrenceRead);
                    updatedCount++;
                }
            }
        }

        if (conduitRunsWithNoId.Count == 0)
        {
            return Result.Text.Succeeded($"Success! Updated runs: {updatedCount}\nNew runs created in dRofus: {createdCount}");
        }
        else
        {
            return Result.Text.PartiallySucceeded($"Partial success! Number of conduit runs that were not matched: {conduitRunsWithNoId.Count}\nNumber of runs skipped with existing dRofus IDs: {existingCount}\nNumber of new conduit runs created in dRofus: {createdCount}");
        }
    }
}