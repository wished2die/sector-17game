using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const int AntiMemory = 3, Statue = 4, Rage = 5, Phase = 6, Doctor = 7;
        float eraseLeft, rageLeft;
        Creature rageTarget;
        internal bool CanRevive => state.role == Doctor;
        internal bool Erasing => eraseLeft > 0;
        internal bool CanEnrage => state.role == Rage && state.roleCooldown <= 0;

        internal void Enrage(Creature enemy)
        {
            rageTarget = enemy;
            rageLeft = 8;
            state.roleCooldown = 60;
            Notice("Ярость · цель " + enemy.Code);
        }

        string RoleStatus()
        {
            string prefix = RoleName(state.role) + "  ";
            if (eraseLeft > 0) return prefix + "Стирание " + Mathf.CeilToInt(eraseLeft) + " с";
            if (rageLeft > 0 && rageTarget != null) return prefix + "Цель " + rageTarget.Code + "  " + Mathf.CeilToInt(rageLeft) + " с";
            if (state.roleCooldown > 0) return prefix + Mathf.CeilToInt(state.roleCooldown) + " с";
            return prefix + (state.role == Rage ? "Пассивно" : state.role == AntiMemory ? $"[{GameKeys.Label(KeyCode.Z)}] 200 энергии" : $"[{GameKeys.Label(KeyCode.Z)}] Готово");
        }

        // HUD only: inactive/ready role is not a permanent key hint.
        string ActiveRoleHudStatus()=>eraseLeft>0 || (rageLeft>0 && rageTarget!=null) || state.roleCooldown>0 ? RoleStatus() : null;

        void TickRole(float dt)
        {
            state.roleCooldown = Mathf.Max(0, state.roleCooldown - dt);
            eraseLeft = Mathf.Max(0, eraseLeft - dt);
            rageLeft = Mathf.Max(0, rageLeft - dt);
            if (GameKeys.Down(KeyCode.Z)) ActivateRole();
        }

        void ActivateRole()
        {
            if (state.roleCooldown > 0) return;
            switch (state.role)
            {
                case AntiMemory:
                    if (!creativeMode && energy < 200) { Notice("Нужно 200 энергии"); return; }
                    energy -= 200;
                    eraseLeft = 30;
                    state.roleCooldown = 300;
                    Notice("Скройтесь из виду на 2 секунды");
                    break;
                case Statue:
                    if (Encounter.Creatures.Exists(c => c != null && c.Watching(this)))
                    { Notice("На вас смотрят"); return; }
                    if (ShiftRole(false)) state.roleCooldown = 50;
                    break;
                case Phase:
                    if (ShiftRole(true)) state.roleCooldown = 600;
                    break;
                case Doctor:
                    Creature nearest = null;
                    float range = 1.8f;
                    foreach (var c in Encounter.Creatures)
                    {
                        if (c == null || !c.Treatable || !Interior.Clear(PlayerPosition,c.Position)) continue;
                        float distance = Vector3.Distance(PlayerPosition,c.Position);
                        if (distance >= range) continue;
                        nearest = c;
                        range = distance;
                    }
                    if (nearest == null) { Notice("Нет цели для реанимации рядом"); return; }
                    if (nearest.Companion) nearest.Stabilize();
                    else
                    {
                        var minion = Encounter.SpawnAt(nearest.Position,"049-2");
                        minion.TestSpawn = nearest.TestSpawn;
                        minion.Raise();
                        Destroy(nearest.gameObject);
                    }
                    state.roleCooldown = 420;
                    Notice(nearest.Companion ? "Спутник стабилизирован" : "Миньон поднят на 30 с");
                    break;
            }
        }

        bool ShiftRole(bool phase)
        {
            const int walls = 1 << 8;
            var direction = pawn.forward;
            var origin = PlayerPosition + Vector3.up * .9f;
            float start = 5, end = 1, step = -.15f;
            if (phase)
            {
                if (!Physics.Raycast(origin,direction,out var wall,1.5f,walls,QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(wall.normal.y) > .3f)
                { Notice("Подойдите к перегородке"); return false; }
                start = wall.distance + .45f;
                end = wall.distance + 1.35f;
                step = .05f;
            }
            else if (Physics.CapsuleCast(PlayerPosition + Vector3.up * .4f,PlayerPosition + Vector3.up * 1.4f,
                .32f,direction,out var block,5,walls,QueryTriggerInteraction.Ignore))
                start = block.distance - .06f;

            for (float d = start; phase ? d <= end : d >= end; d += step)
            {
                if (!Physics.Raycast(origin + direction*d, Vector3.down, out var floor,1.5f,walls,QueryTriggerInteraction.Ignore)
                    || floor.normal.y < .8f || floor.point.y > PlayerPosition.y + .35f) continue;
                var point = floor.point + Vector3.up * .03f;
                if(!PlayerBoundaryAllows(point))continue;
                if (Physics.CheckCapsule(point + Vector3.up * .36f,point + Vector3.up * 1.44f,
                    .34f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                Teleport(point,yaw);
                rollClock = dashClock = 0;
                return true;
            }
            Notice("Нет свободного места для перемещения");
            return false;
        }
    }
}
