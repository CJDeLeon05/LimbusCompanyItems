using System.Collections.Generic;

namespace LimbusCompanyItems
{
    /// <summary>
    /// A player's config file keeps every number it was first written with, so a changed default never reaches anyone who
    /// already has the mod. The file also records each setting's default at the time, right above its value: a value equal
    /// to that was never touched, so it's dropped before the settings are read and the new default takes its place. A value
    /// that differs is the player's own and stays.
    /// </summary>
    internal static class ConfigUpdate
    {
        const string DefaultMark = "# Default value:";

        /// <summary>The file's lines without the values nobody changed.</summary>
        internal static List<string> WithoutUntouched(IEnumerable<string> lines)
        {
            var kept = new List<string>();
            string def = null;
            foreach (var line in lines)
            {
                var l = line.Trim();
                if (l.StartsWith(DefaultMark)) def = l.Substring(DefaultMark.Length).Trim();
                else if (l.StartsWith("[")) def = null;
                else if (l.Length > 0 && !l.StartsWith("#"))
                {
                    int eq = l.IndexOf('=');
                    bool untouched = eq > 0 && l.Substring(eq + 1).Trim() == def;
                    def = null;
                    if (untouched) continue;
                }
                kept.Add(line);
            }
            return kept;
        }
    }
}
