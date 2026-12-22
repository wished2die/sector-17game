using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Test the production Q-placement ray and transaction without adding devices to the real world.
        // No frame advances while the temporary pawn and unloaded zone index are installed.
        void CheckCreativePlacement()
        {
            var oldPawn = pawn;
            var oldWorld = world;
            var oldDevices = state.devices;
            int oldBlueprint = blueprint;
            bool oldMode = creativeMode;
            int scrap = Supplies.Slot("scrap"), cell = Supplies.Slot("cell");
            int oldScrap = state.pack[scrap], oldCells = state.pack[cell];
            var fixture = new GameObject("Creative placement check");
            try
            {
                var anchor = new GameObject("Test player anchor").transform;
                anchor.SetParent(fixture.transform, false);
                anchor.position = new Vector3(0, 1000, 0);
                pawn = anchor;
                world = new ZoneWorld(this, art, fixture.transform, state.seed);
                state.devices = new System.Collections.Generic.List<FieldDevice>();
                state.pack[scrap] = state.pack[cell] = 0;
                blueprint = -1;
                Physics.SyncTransforms();
                PlaceDevice();
                Check(state.devices.Count == 0 && blueprint == -1,
                    "creative deployment still requires a real level surface");

                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.SetParent(fixture.transform, false);
                floor.transform.position = pawn.position + pawn.forward * 2.25f - Vector3.up * .1f;
                floor.transform.localScale = new Vector3(2f, .2f, 2f);
                Physics.SyncTransforms();
                PlaceDevice();
                Check(state.devices.Count == 1 && state.devices[0].department == -1 &&
                    Mathf.Abs(state.devices[0].position.y - pawn.position.y) < .02f && blueprint == -2 &&
                    state.pack[scrap] == 0 && state.pack[cell] == 0,
                    "creative deploys a real terminal blueprint with zero materials on a valid surface");

                RunCommand("creative off");
                blueprint = 0;
                PlaceDevice();
                Check(state.devices.Count == 1 && blueprint == 0,
                    "survival refuses to place an unpaid device on the same valid surface");
                state.pack[scrap] = 4;
                state.pack[cell] = 1;
                PlaceDevice();
                Check(state.devices.Count == 2 && state.devices[1].department == 0 && blueprint == -2 &&
                    state.pack[scrap] == 0 && state.pack[cell] == 0,
                    "survival deploys a camera and charges four scrap and one cell exactly once");
            }
            finally
            {
                pawn = oldPawn; world = oldWorld;
                state.devices = oldDevices;
                state.pack[scrap] = oldScrap; state.pack[cell] = oldCells;
                blueprint = oldBlueprint;
                RunCommand(oldMode ? "creative on" : "creative off");
                fixture.SetActive(false);
                Destroy(fixture);
                Physics.SyncTransforms();
            }
        }

        // Standalone regression check: all inventory mutations go to an isolated expedition.
        IEnumerator VerifyCreativeMode()
        {
            if (!verifying || !SaveDisk.TestMode || state == null)
            {
                Check(false, "creative checks require a live isolated verification session");
                yield break;
            }

            var original = state;
            var oldPanel = panel;
            bool oldMode = creativeMode;
            string oldInput = consoleInput, oldResult = consoleResult, oldCommand = lastCommand;
            string oldNotice = notice;
            float oldNoticeUntil = noticeUntil;

            try
            {
                state = JsonUtility.FromJson<ExpeditionSave>(JsonUtility.ToJson(original));
                Array.Clear(state.pack, 0, state.pack.Length);
                Array.Clear(state.clearance, 0, state.clearance.Length);
                SyncPackSlots();
                int stone = Supplies.Stone, stick = Supplies.Stick, axe = Supplies.Hatchet;
                int bandage = Supplies.Slot("bandage"), serum = Supplies.Slot("serum");
                int scrap = Supplies.Slot("scrap"), sample = Supplies.Slot("sample");
                var axeRecipe = Array.Find(QuickRecipes, r => r.Result == axe);

                string Submit(string line)
                {
                    consoleInput = line;
                    SubmitConsoleCommand();
                    return consoleResult;
                }
                bool StatusIs(string text, string expect) =>
                    text != null && text.IndexOf(expect, StringComparison.OrdinalIgnoreCase) >= 0;
                int Placements(int item) =>
                    Array.FindAll(state.packLayout, x => x == item + 1).Length +
                    Array.FindAll(state.packBelt, x => x == item + 1).Length;

                Open(Panel.Console);
                Check(!creativeMode && StatusIs(Submit("creative status"), "OFF"),
                    "creative is OFF when a fresh expedition starts");
                Check(StatusIs(Submit("help"), "creative") && StatusIs(Submit("items"), "hatchet"),
                    "console advertises creative and lists the actual hatchet ID");
                Submit("give stone 2");
                Check(state.pack[stone] == 0, "give cannot put items in a survival inventory");
                Check(StatusIs(Submit("  CreaTive ON  "), "ON") && creativeMode &&
                    consoleInput == "" && lastCommand.Trim().Equals("creative on", StringComparison.OrdinalIgnoreCase),
                    "normal console submission trims, executes and records creative on");
                Submit("creative on");
                Submit("creative unknown");
                Submit("creative off extra");
                Check(creativeMode && StatusIs(Submit("creative"), "ON") &&
                    StatusIs(Submit("creative status"), "ON") && creativeMode,
                    "repeating on, querying status or entering invalid syntax never toggles the mode");

                // Keep the command visible alongside its last executed result in the console capture.
                consoleInput = "creative status";
                yield return CaptureFrame("creative-console");
                consoleInput = "";

                Open(Panel.Inventory);
                bool craftable = CanQuickCraft(axeRecipe);
                bool first = QuickCraft(axeRecipe);
                Check(craftable && first && state.pack[axe] == 1 && state.pack[stone] == 0 &&
                    state.pack[stick] == 0 && Placements(axe) == 1,
                    "creative crafts an axe with an empty inventory into exactly one grid slot");
                state.pack[stone] = axeRecipe.Cost + 1;
                state.pack[stick] = axeRecipe.ExtraCost;
                Check(QuickCraft(axeRecipe) && state.pack[axe] == 2 && Placements(axe) == 1 &&
                    state.pack[stone] == axeRecipe.Cost + 1 && state.pack[stick] == axeRecipe.ExtraCost,
                    "creative preserves both existing ingredient stacks on repeat craft");

                Open(Panel.Workbench);
                bool paidBypass = Fabricate("scrap", 1, "bandage", 2);
                bool locked = !Manufacture(0, bandage, 1, sample, "serum");
                state.clearance[0] = true;
                Check(paidBypass && state.pack[scrap] == 0 && locked && state.pack[serum] == 0 &&
                    Manufacture(0, bandage, 1, sample, "serum") && state.pack[serum] == 1 &&
                    state.pack[bandage] == 2 && state.pack[sample] == 0,
                    "creative waives workbench materials but not department clearance");

                Open(Panel.Console);
                CheckCreativePlacement();
                Submit("give hatchet"); Submit("give hatchet 2");
                Check(state.pack[axe] == 5 && Placements(axe) == 1,
                    "creative give uses real stacks and respects default and explicit amounts");
                Submit("give hatchet 0"); Submit("give hatchet -1"); Submit("give hatchet 1000");
                Submit("give hatchet NaN"); Submit("give hatchet 2 extra"); Submit("give not-an-item");
                Check(state.pack[axe] == 5, "invalid give syntax or amount leaves the stack unchanged");
                state.pack[axe] = int.MaxValue - 1;
                Submit("give hatchet 2");
                Check(state.pack[axe] == int.MaxValue - 1, "creative grant cannot overflow an existing stack");
                state.pack[axe] = 5;

                Submit("creative off"); Submit("creative off"); Submit("give hatchet");
                Check(!creativeMode && StatusIs(Submit("creative status"), "OFF") && state.pack[axe] == 5,
                    "creative off is idempotent and disables further grants without deleting existing items");
                Open(Panel.Workbench);
                Check(!Fabricate("scrap", 1, "bandage", 2) && !Manufacture(0, bandage, 1, sample, "serum") &&
                    state.pack[bandage] == 2 && state.pack[serum] == 1,
                    "disabling creative restores material requirements on both workbench paths");
                Open(Panel.Inventory);
                state.pack[stick] = 0;
                Check(!CanQuickCraft(axeRecipe) && !QuickCraft(axeRecipe) && state.pack[axe] == 5 &&
                    state.pack[stone] == axeRecipe.Cost + 1,
                    "survival refuses a missing second ingredient without partially charging the first");
                state.pack[stick] = axeRecipe.ExtraCost;
                Check(QuickCraft(axeRecipe) && state.pack[axe] == 6 && state.pack[stone] == 1 &&
                    state.pack[stick] == 0 && Placements(axe) == 1,
                    "survival consumes both real costs once and keeps one axe stack");
            }
            finally
            {
                state = original;
                RunCommand(oldMode ? "creative on" : "creative off");
                Open(oldPanel);
                RefreshHeldItem();
                consoleInput = oldInput; consoleResult = oldResult; lastCommand = oldCommand;
                notice = oldNotice; noticeUntil = oldNoticeUntil;
            }
        }
    }
}
