namespace ConduitHandler;

public class AssistantArgs
{
    [Description("Dry run"), ControlData]
    public bool UserArgsDryRun { get; set; } = false;

    [Description("Dictionary containing conduit sizes"), ControlData(ToolTip = "Example: occurrence_data_23_10_06_01")]
    public Dictionary<string, string> UserArgsConduitSizes { get; set; } = new();

    [Description("Dictionary containing Revit parameters"), ControlData(ToolTip = "test")]
    public static Dictionary<string, string> UserArgsRevitParameters { get; set; } = new()
    {
        { "RevitCheckbox", "" },
        { "RevitTag", "" },
        { "RevitDrofusId", "" },
        { "RevitRunGuid", "" },
        { "RevitAdditionalProp1", "" },
        { "RevitAdditionalProp2", "" },
        { "RevitAdditionalProp3", "" },
        { "RevitAdditionalProp4", "" },
        { "RevitAdditionalStatusProp1", "" }

    };

    [Description("Dictionary containing dRofus parameters"), ControlData]
    public static Dictionary<string, string> UserArgsDrofusParameters { get; set; } = new()
    {
        { "DrofusModelName", "" },
        { "DrofusLengthDouble", "" },
        { "DrofusAdditionalProp1", "" },
        { "DrofusAdditionalProp2", "" },
        { "DrofusAdditionalProp3", "" },
        { "DrofusAdditionalProp4", "" },
        { "DrofusAdditionalStatusProp1", "" },
    };

    public static (bool isValid, string errorMessage) ValidateRequiredParameters()
    {
        var missingParams = new List<string>();

        // Check required Revit parameters
        var requiredRevitParams = new[] { "RevitCheckbox", "RevitTag", "RevitDrofusId", "RevitRunGuid" };
        foreach (var param in requiredRevitParams)
        {
            if (!UserArgsRevitParameters.ContainsKey(param) || string.IsNullOrWhiteSpace(UserArgsRevitParameters[param]))
            {
                missingParams.Add($"Revit parameter: {param}");
            }
        }

        // Check required dRofus parameters
        var requiredDrofusParams = new[] { "DrofusModelName", "DrofusLengthDouble" };
        foreach (var param in requiredDrofusParams)
        {
            if (!UserArgsDrofusParameters.ContainsKey(param) || string.IsNullOrWhiteSpace(UserArgsDrofusParameters[param]))
            {
                missingParams.Add($"dRofus parameter: {param}");
            }
        }

        if (missingParams.Any())
        {
            return (false, $"Missing required parameters:\n{string.Join("\n", missingParams)}");
        }

        return (true, string.Empty);
    }
}