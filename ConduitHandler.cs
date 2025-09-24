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

        // Build a HashSet of all dRofus occurrence IDs for fast lookup
        var existingDrofusIds = new HashSet<int>(listOfOccurrences.Select(o => o.Id ?? 0));

        // Filter out runs that already have a dRofus occurrence ID in Revit
        var filteredConduitRuns = new List<ConduitRun>();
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
                int occId = param.AsInteger();
                if (occId != 0 && existingDrofusIds.Contains(occId))
                {
                    hasExistingId = true;
                    existingCount++;
                    break;
                }
            }
            if (!hasExistingId)
                filteredConduitRuns.Add(run);
        }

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
                var createdOccurrence = client.CreateOccurrence(occ);
                var createdOccurrenceRead = client.GetOccurrence(createdOccurrence.Id ?? 0, queryOccurrence);
                run.DrofusOccId = createdOccurrenceRead.Id ?? 0;
                run.DrofusTag = createdOccurrenceRead.ClassificationNumber ?? "";
                createdCount++;
            }
        }

        RevitConduits.WriteRunMetadataToRevit(document, filteredConduitRuns, AssistantArgs.UserArgsDrofusId, AssistantArgs.UserArgsDrofusTag);


        if (conduitRunsWithNoId.Count == 0)
        {
            return Result.Text.Succeeded($"Success! Skipped runs with existing dRofus IDs: {existingCount}\nnumber of new conduit runs created in dRofus: {createdCount}");
        }
        else
        {
            return Result.Text.PartiallySucceeded($"Partial success! Number of conduit runs that were not matched: {conduitRunsWithNoId.Count}\nnumber of runs skipped with existing dRofus IDs: {existingCount}\nnumber of new conduit runs created in dRofus: {createdCount}");
        }
    }
}