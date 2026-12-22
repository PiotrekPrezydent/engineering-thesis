namespace ToolCalling.Plugins;

public class ParameterData
{
    // empty for the items of an array
    public string Name { get; set; } = "";
    
    public required string Type { get; set; }
    public string? Description { get; set; }
    
    public bool IsRequired { get; set; } = true;
    
    public bool IsNullable { get; set; } 
    
    public bool HasDefaultValue => DefaultValue != null;
    public object? DefaultValue { get; set; }
    
    public ParameterData? Items { get; set; }
    
    public List<ParameterData>? Properties { get; set; }
    
    public List<string>? EnumValues { get; set; }
}