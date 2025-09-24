namespace ConduitHandler;

public class AssistantArgs
{

    [Description("dRofus parameter for storing length (internal API name (double)"), ControlData(ToolTip = "Example: occurrence_data_23_10_01_01")]
    public string UserArgsDrofusLengthParam { get; set; } = "";

    [Description("Revit parameter name for storing dRofus tag (STR)"), ControlData(ToolTip = "Example: FOB_Merkestreng")]
    public static string UserArgsDrofusTag { get; set; } = "";

    [Description("Revit parameter name for storing dRofus ID (INT)"), ControlData(ToolTip = "Example: drofus_occurrence_id")]
    public static string UserArgsDrofusId { get; set; } = "";

    [Description("Revit parameter name for storing run GUID (STR)"), ControlData(ToolTip = "Example: MC Object Variable 3")]
    public static string UserArgsRevitParamGuid { get; set; } = "";

    [Description("dRofus parameter name for storing model name (internal API name (STR)"), ControlData(ToolTip = "Example: model_name_drofus")]
    public string UserArgsDrofusModelName { get; set; } = "";

    [Description("Dictionary for listing conduit sizes"), ControlData(ToolTip = "Sample tooltip")]
    public Dictionary<string, string> UserArgsConduitSizes { get; set; } = new();
}