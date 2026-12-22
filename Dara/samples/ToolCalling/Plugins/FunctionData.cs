namespace ToolCalling.Plugins;

public class FunctionData
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    
    public List<ParameterData> Parameters { get; set; } = [];
    
    public string? ReturnType { get; set; }
}