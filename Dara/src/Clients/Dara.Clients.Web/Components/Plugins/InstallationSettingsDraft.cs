using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Values;
using Dara.Contracts.Types;

namespace Dara.Clients.Web.Components.Plugins;

// what the form of the settings edits: a switch per method and a field per parameter of a method. A field belongs to one
// method only, so a value never reaches another method that has a parameter of the same name
public sealed class InstallationSettingsDraft
{
    public IReadOnlyList<Method> Methods { get; }

    // settings the target release does not know; a save drops them
    public IReadOnlyList<InstallationSettingResponse> Outdated { get; }

    public InstallationSettingsDraft(IReadOnlyList<MethodResponse> methods, IReadOnlyList<InstallationSettingResponse> settings)
    {
        Methods = methods.Select(m => new Method(m)).ToList();
        Outdated = settings.Where(s => s.IsOutdated).ToList();

        foreach (var setting in settings.Where(s => !s.IsOutdated))
        {
            var method = Methods.FirstOrDefault(m => m.Key == setting.MethodKey);
            if (method is null)
                continue;

            if (setting.Kind == InstallationSettingKinds.DisableMethod)
                method.Enabled = false;
            else if (method.Parameters.FirstOrDefault(p => p.Name == setting.ParameterName) is { } parameter)
                parameter.Take(setting.Kind, setting.ValueJson);
        }
    }

    // the whole list to save, null when a field has a text that is no value of its type (the field says why)
    public IReadOnlyList<InstallationSettingRequest>? ToRequests()
    {
        var settings = Methods
            .Where(m => !m.Enabled)
            .Select(m => new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, m.Key, null, null))
            .ToList();

        var valid = true;
        foreach (var method in Methods)
        {
            foreach (var parameter in method.Parameters)
            {
                parameter.Error = null;
                if (parameter.Mode.Length == 0)
                    continue;

                parameter.Error = parameter.TryToJson(out var json);
                if (parameter.Error is null)
                    settings.Add(new InstallationSettingRequest(parameter.Mode, method.Key, parameter.Name, json));
                else
                    valid = false;
            }
        }

        return valid ? settings : null;
    }

    public sealed class Method(MethodResponse method)
    {
        public string Key { get; } = method.Key;
        public string? Description { get; } = method.Description;
        public bool Enabled { get; set; } = true;

        // the parameters the owner of the plugin lets an installation set
        public IReadOnlyList<Parameter> Parameters { get; } = method.Parameters
            .Where(p => p.IsConfigurable)
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new Parameter(p.Name, p.Type, p.IsHidden, p.DefaultJson))
            .ToList();
    }

    public sealed class Parameter(string name, TypeDescription type, bool hidden, string? codeDefault)
    {
        public string Name { get; } = name;
        public TypeDescription Type { get; } = type;
        public bool Hidden { get; } = hidden;
        public string? CodeDefault { get; } = codeDefault;

        private string? savedJson;
        private string savedText = "";

        // empty, or one of InstallationSettingKinds for a value
        public string Mode { get; set; } = "";
        public string Text { get; set; } = "";
        public string? Error { get; set; }

        public void Take(string mode, string? json)
        {
            (Mode, Text) = (mode, TypeText.ToEditText(json));
            (savedJson, savedText) = (json, Text);
        }

        // a text nobody changed gives the saved value back: an empty one may be null or an empty string
        public string? TryToJson(out string json)
        {
            if (savedJson is null || Text != savedText)
                return TypeText.TryToJson(Text, Type, out json);

            json = savedJson;
            return null;
        }
    }
}
