using System.IO;
using UnityEngine;

namespace MomentCapsule.Panel
{
    /// Where the editor looks for moments.
    public static class MomentPaths
    {
        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// The settings' output folder; a relative one is taken from the project root.
        public static string OutputDirectory(MomentSettings settings)
        {
            string configured = settings.OutputDirectory;
            if (string.IsNullOrEmpty(configured) || Path.IsPathRooted(configured))
            {
                return settings.ResolveOutputDirectory();
            }

            return Path.GetFullPath(Path.Combine(ProjectRoot, configured));
        }

        public static MomentLibrary Library()
        {
            return new MomentLibrary(OutputDirectory(MomentSettings.Load()));
        }
    }
}
