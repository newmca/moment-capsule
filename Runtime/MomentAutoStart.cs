using System;
using UnityEngine;

namespace MomentCapsule
{
    /// Starts the capsule by itself when play begins, so a project needs no host code: in the
    /// editor and development builds, when the saved settings ask for it, and never during a
    /// Test Framework run. A host that wants to decide for itself sets `Allowed` to false.
    public static class MomentAutoStart
    {
        private const string TestControllerType =
            "UnityEngine.TestTools.TestRunner.PlaymodeTestsController, UnityEngine.TestRunner";

        /// False keeps the capsule from starting by itself for the rest of the session.
        public static bool Allowed { get; set; } = true;

        public static bool ShouldStart(MomentSettings settings, bool isEditor, bool isDebugBuild, bool testRun)
        {
            return settings != null && settings.AutoStart && (isEditor || isDebugBuild) && !testRun;
        }

        /// Whether the Test Framework is driving this play session: its controller object is in
        /// the scene. The type is looked up by name, so the package needs no test assembly.
        public static bool IsTestRun()
        {
            Type controller = Type.GetType(TestControllerType);
            return controller != null
                && UnityEngine.Object.FindObjectsByType(
                    controller, FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Allowed = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartWhenPlayBegins()
        {
            if (!Allowed || MomentCapsuleBehaviour.Exists)
            {
                return;
            }

            MomentSettings settings = MomentSettings.Load();
            if (ShouldStart(settings, Application.isEditor, Debug.isDebugBuild, IsTestRun()))
            {
                MomentCapsuleBehaviour.GetOrCreate(settings);
            }
        }
    }
}
