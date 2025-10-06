namespace ConduitHandler;

public class AssistantArgs
{
    [Description("Revit: Checkbox"), ControlData(ToolTip = "Example: PGF_RIE_SkalOverføres")]
    public static string UserArgsCheckbox { get; set; } = "";

    [Description("Revit: dRofus Tag (STR)"), ControlData(ToolTip = "Example: FOB_Merkestreng")]
    public static string UserArgsDrofusTag { get; set; } = "";

    [Description("Revit: dRofus ID (INT)"), ControlData(ToolTip = "Example: drofus_occurrence_id")]
    public static string UserArgsDrofusId { get; set; } = "";

    [Description("Revit: Run GUID (STR)"), ControlData(ToolTip = "Example: MC Object Variable 3")]
    public static string UserArgsRevitParamGuid { get; set; } = "";

    [Description("Revit: Area Code (STR)"), ControlData(ToolTip = "Example: FOB_Omraade")]
    public static string UserArgsAreaCode { get; set; } = "";

    [Description("Revit: Enterprise ID (STR)"), ControlData(ToolTip = "Example: FOB_Entreprise")]
    public static string UserArgsEnterpriseId { get; set; } = "";

    [Description("Revit: Status Code (STR)"), ControlData(ToolTip = "Example: FOB_Status")]
    public static string UserArgsStatusCode { get; set; } = "";

    [Description("Revit: Start Location (STR)"), ControlData(ToolTip = "Sample tooltip")]
    public static string UserArgsStartLocation { get; set; } = "";

    [Description("Revit: End Location (STR)"), ControlData(ToolTip = "Example: FOB_EndLocation")]
    public static string UserArgsEndLocation { get; set; } = "";

    [Description("dRofus: model name (STR)"), ControlData(ToolTip = "Example: model_name_drofus")]
    public string UserArgsDrofusModelName { get; set; } = "";

    [Description("dRofus: Length (double)"), ControlData(ToolTip = "Example: occurrence_data_23_10_01_01")]
    public string UserArgsDrofusLengthParam { get; set; } = "";

    [Description("dRofus: Status code (STR)"), ControlData(ToolTip = "Example: FOB_EndLocation")]
    public string UserArgsDrofusStatusCode { get; set; } = "";

    [Description("dRofus: Enterprise Code"), ControlData(ToolTip = "Example: occurrence_data_23_10_02_01")]
    public string UserArgsDrofusEntCode { get; set; } = "";

    [Description("dRofus: Area Code"), ControlData(ToolTip = "Example: occurrence_data_23_10_06_01")]
    public string UserArgsDrofusAreaCode { get; set; } = "";

    [Description("dRofus: Start location (STR)"), ControlData(ToolTip = "Example: FOB_EndLocation")]
    public string UserArgsDrofusStartLocation { get; set; } = "";

    [Description("dRofus: End location (STR)"), ControlData(ToolTip = "Example: FOB_EndLocation")]
    public string UserArgsDrofusEndLocation { get; set; } = "";

    [Description("Dictionary containing conduit sizes"), ControlData(ToolTip = "Example: occurrence_data_23_10_06_01")]
    public Dictionary<string, string> UserArgsConduitSizes { get; set; } = new();


}