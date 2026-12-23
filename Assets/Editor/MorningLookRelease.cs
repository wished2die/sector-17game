using UnityEngine;
namespace Sector17.EditorTools
{
    // Explicit batch calibration for the 0.24 world look. Independent of the one-shot scene setup.
    public static class MorningLookRelease
    {
        public static void BuildWindows()
        {
            global::GraphicsMaterialCalibrator.ApplyReleaseCalibration();
            global::GraphicsMaterialCalibrator.ApplyReleaseCalibration();
            GraphicsUpgraderWindow.CheckMorningUndo();
            Debug.Log("S17_MORNING_RELEASE_CHECKS_OK");
            SectorBuild.Windows();
        }
    }
}
