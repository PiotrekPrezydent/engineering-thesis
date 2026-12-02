using System;

namespace Dara.Analyzers.Attributes;

public record AttributeUsageData(AttributeTargets Targets, bool AllowMultiple = false, bool Inherited = false);