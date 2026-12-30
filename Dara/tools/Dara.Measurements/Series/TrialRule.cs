using Dara.Measurements.Common;
using Dara.Measurements.Servers;

namespace Dara.Measurements.Series;

// a result for the thesis needs the settings of the method and a build that can be repeated, anything else has to say
// that it is a trial
public static class TrialRule
{
    public static void Check(bool isTrial, ServerBuild build, IReadOnlyList<string> otherReasons)
    {
        var reasons = otherReasons.ToList();
        if (build.Configuration != "Release")
            reasons.Add($"a {build.Configuration} build");
        if (build.Commit.Length == 0)
            reasons.Add("a build that does not know its commit");

        if (reasons.Count > 0 && !isTrial)
            throw new Refusal($"these results are not for the thesis: {string.Join("; ", reasons)}; add --trial to mark them");
    }
}
