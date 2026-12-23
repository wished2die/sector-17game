using UnityEngine;
namespace Sector17.EditorTools
{
    // Batch release only: ordinary player or editor startup never edits assets.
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
