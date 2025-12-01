using ConduitHandler.Services;

namespace ConduitHandler;

public class ConduitHandlerCommand : IRevitExtension<AssistantArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, AssistantArgs args, CancellationToken cancellationToken)
    {
        try
        {
            // Validate required parameters
            var (isValid, errorMessage) = AssistantArgs.ValidateRequiredParameters();
            if (!isValid)
                return Result.Text.Failed(errorMessage);

            // Validate inputs
            var document = context.UIApplication.ActiveUIDocument?.Document;
            if (document is null)
                return Result.Text.Failed("Revit has no active model open");

            if (!RevitConduits.ParameterChecker(document))
                return Result.Text.Failed("Required parameters are not present in the current model");

            // Initialize services
            var client = DrofusService.CreateClient(document);

            var test = client.GetDatabaseAndProjectId().ToString();


            var drofusService = new DrofusService(client);
            var processor = new ConduitRunProcessor();

            // Get data
            var conduitRuns = RevitConduits.GetConduitRuns(document, cancellationToken);
            var existingDrofusIds = drofusService.GetExistingDrofusIds(cancellationToken);

            // Process conduit runs
            var (newRuns, existingRuns, existingCount, totalRunsFound, skippedUnchecked) = processor.ProcessAndFilterConduitRuns(document, conduitRuns, existingDrofusIds);

            // Assign dRofus item IDs
            RevitConduits.AssignDrofusItemIds(newRuns, args.UserArgsConduitSizes);
            var conduitRunsWithNoId = processor.GetRunsWithoutItemIds(newRuns);

            // Process runs in dRofus
            var (createdCount, updatedCount) = drofusService.ProcessConduitRuns(newRuns, existingRuns, document, args.UserArgsDryRun);

            // Write metadata back to Revit (if not dry run)
            if (!args.UserArgsDryRun)
            {
                RevitConduits.WriteRunMetadataToRevit(document, newRuns,
                    AssistantArgs.UserArgsRevitParameters["RevitDrofusId"],
                    AssistantArgs.UserArgsRevitParameters["RevitTag"]);
                
                RevitConduits.WriteRunTagsToRevit(document, existingRuns,
                    AssistantArgs.UserArgsRevitParameters["RevitTag"]);
            }

            // Generate result message
            var resultMessage = processor.GenerateResultMessage(existingCount, createdCount, updatedCount, conduitRunsWithNoId.Count, args.UserArgsDryRun, totalRunsFound, skippedUnchecked);

            return conduitRunsWithNoId.Count == 0
                ? Result.Text.Succeeded(resultMessage)
                : Result.Text.PartiallySucceeded(resultMessage);
        }
        catch (OperationCanceledException)
        {
            return Result.Text.PartiallySucceeded("Operation was canceled by the user.");
        }
        catch (Exception ex)
        {
            return Result.Text.Failed($"An error occurred: {ex.Message}");
        }
    }
}