namespace ConduitHandler.Services
{
    public class ConduitRunProcessor
    {
        public (List<ConduitRun> newRuns, List<ConduitRun> existingRuns, int existingCount, int totalRunsFound, int skippedUnchecked) 
            ProcessAndFilterConduitRuns(Document document, List<ConduitRun> conduitRuns, HashSet<int> existingDrofusIds)
        {
            var filteredConduitRuns = new List<ConduitRun>();
            var existingConduitRuns = new List<ConduitRun>();
            int existingCount = 0;
            int totalRunsFound = conduitRuns.Count;

            foreach (var run in conduitRuns)
            {
                bool hasExistingId = false;
                foreach (var elemId in run.ConnectedElementIds)
                {
                    var element = document.GetElement(elemId);
                    var param = element.LookupParameter(AssistantArgs.UserArgsRevitParameters["RevitDrofusId"]);
                    if (param == null)
                    {
                        throw new InvalidOperationException(
                            $"Parameter '{AssistantArgs.UserArgsRevitParameters["RevitDrofusId"]}' not found on element {element.Id}.");
                    }

                    int occId = ExtractOccurrenceId(param);

                    if (occId != 0 && existingDrofusIds.Contains(occId))
                    {
                        run.DrofusOccId = occId;
                        hasExistingId = true;
                        existingCount++;
                        existingConduitRuns.Add(run);
                        break;
                    }
                }
                
                if (!hasExistingId)
                    filteredConduitRuns.Add(run);
            }

            // Count runs before checkbox filtering
            int runsBeforeCheckboxFilter = filteredConduitRuns.Count;
            
            // Filter to only include checked runs
            filteredConduitRuns = filteredConduitRuns.Where(run => run.IsChecked).ToList();
            
            // Calculate how many were skipped due to unchecked boxes
            int skippedUnchecked = runsBeforeCheckboxFilter - filteredConduitRuns.Count;

            return (filteredConduitRuns, existingConduitRuns, existingCount, totalRunsFound, skippedUnchecked);
        }

        public List<ConduitRun> GetRunsWithoutItemIds(List<ConduitRun> conduitRuns)
        {
            return conduitRuns.Where(run => run.DrofusItemId == 0).ToList();
        }

        private static int ExtractOccurrenceId(Parameter param)
        {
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
            
            return occId;
        }

        public string GenerateResultMessage(int existingCount, int createdCount, int updatedCount, int conduitRunsWithNoIdCount, bool isDryRun, int totalRunsFound, int skippedUnchecked)
        {
            var statsInfo = $"Total conduit runs found: {totalRunsFound}";
            if (skippedUnchecked > 0)
            {
                statsInfo += $"\nSkipped (unchecked): {skippedUnchecked}";
                var remainingAfterCheckbox = totalRunsFound - skippedUnchecked;
                statsInfo += $"\nRemaining runs to process: {remainingAfterCheckbox}";
            }
            
            if (conduitRunsWithNoIdCount == 0)
            {
                if (isDryRun)
                {
                    return $"{statsInfo}\n\nDRY RUN - No changes made!\nWould update runs: {updatedCount}\nWould create new runs in dRofus: {createdCount}";
                }
                else
                {
                    return $"{statsInfo}\n\nSuccess! Updated runs: {updatedCount}\nNew runs created in dRofus: {createdCount}";
                }
            }
            else
            {
                if (isDryRun)
                {
                    return $"{statsInfo}\n\nDRY RUN - No changes made!\n" +
                        $"Conduit runs with dimensions NOT specified in config: {conduitRunsWithNoIdCount}\n" +
                        $"Runs skipped (already have existing dRofus IDs): {existingCount}\n" +
                        $"New conduit runs that WOULD be created in dRofus: {createdCount}";
                }
                else
                {
                    return $"{statsInfo}\n\nPartial success!\n" +
                        $"Conduit runs with dimensions NOT specified in config: {conduitRunsWithNoIdCount}\n" +
                        $"Runs skipped (already have existing dRofus IDs): {existingCount}\n" +
                        $"New conduit runs created in dRofus: {createdCount}";
                }
            }
        }
    }
}