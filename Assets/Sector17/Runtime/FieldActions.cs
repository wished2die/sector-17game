using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        float Stat(int number) => (2 + state.ranks[number]) *
            (adrenaline > 0 && number != 2 ? 2 : 1);

        void ToggleFlashlight()
        {
            if(HeldSupply!=Supplies.Flashlight) { Notice("Сначала возьмите фонарь в руку"); return; }
            if(battery<=0) { Notice("Фонарь разряжен · нужна батарея"); return; }
            flashOn = !flashOn;
            UpdateFlashlightPower();
            Sound("relay", .28f);
        }

        void Movement(float dt)
        {
            if(passengerRiding){ResetSprintCamera();PassengerMovement();return;}
            if(driving){ResetSprintCamera();DriveMovement(dt);return;}
            if (!verifying)
            {
                float mouse=sensitivity*Mathf.Clamp(eye.fieldOfView/FieldFov,.32f,1);
                yaw += Input.GetAxisRaw("Mouse X") * mouse;
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * mouse, -83, 83);
            }
            pawn.rotation = Quaternion.Euler(0, yaw, 0);
            float x = (GameKeys.Held(KeyCode.D) ? 1 : 0) - (GameKeys.Held(KeyCode.A) ? 1 : 0);
            float z = (GameKeys.Held(KeyCode.W) ? 1 : 0) - (GameKeys.Held(KeyCode.S) ? 1 : 0);
            if(noclipActive)
            {
                float y=(GameKeys.Held(KeyCode.Space)?1:0)-
                    (GameKeys.Held(KeyCode.LeftControl)?1:0);
                ResetSprintCamera();StepNoclip(new Vector3(x,y,z),dt,GameKeys.Held(KeyCode.LeftShift));
                ReadHotbarInput(false);
                UpdateHeldAction(dt,GameKeys.Down(KeyCode.R),false);
                UpdateExpeditionLocomotion(0,true,false,false,dt);
                PoseHeldHand(HandMotion(dt,false,0));
                return;
            }
            ReadHotbarInput();
            Tick714Input();
            bool armed=RangedCatalog.IsWeapon(HeldSupply);
            bool pressedR=GameKeys.Down(KeyCode.R);
            bool altR=Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);
            Vector3 direction = Vector3.ClampMagnitude(pawn.right * x + pawn.forward * z, 1);
            bool wantsCrouch = GameKeys.Held(KeyCode.LeftControl) || GameKeys.Held(KeyCode.C);
            bool duck=wantsCrouch||(crouched&&!CanStandHere());
            if(duck!=crouched||controller.height!=(duck?1.14f:1.76f)){
                crouched=duck;
                controller.height=crouched?1.14f:1.76f;
                controller.center=Vector3.up*(controller.height*.5f);
            }
            bool grounded=SampleFootSupport();
            bool wantsSprint = !crouched && grounded && direction.sqrMagnitude > .2f && GameKeys.Held(KeyCode.LeftShift)
                && !(armed && Input.GetMouseButton(1));
            float regen=Mathf.Max(1,(7+Stat(1))*(1-trauma[1]*.59f))*Sleep966Recovery;
            float previousStamina=stamina;
            float availableStamina=stamina;
            bool sprinting;
            if(creativeMode){sprinting=wantsSprint;sprintRecovering=false;}
            else{sprinting=StepSprintStamina(wantsSprint,dt,MaxStamina,regen,ref availableStamina,ref sprintRecovering);stamina=availableStamina;}
            float recovered=Mathf.Max(0,stamina-previousStamina);
            Running=sprinting;
            float speed=FootMoveSpeed(sprinting)*InteractiveMoveMultiplier()*Ring714MoveFactor;
            if (GameKeys.Down(KeyCode.B)) Blink();
            if (GameKeys.Down(KeyCode.I))
            {
                int scanCost=ClockworkScanCost;
                if (!creativeMode && energy < scanCost) Notice("Для сканирования нужно "+scanCost+" энергии");
                else
                {
                    energy -= scanCost;
                    scanUntil = Mathf.Max(scanUntil, Time.time + ClockworkScanSeconds);
                    Sound("relay", .43f);
                }
            }
            bool acrobat = Level(Perk.Roll)>0;
            int rollCost = acrobat ? 8 : 18;
            if (!Ring714Active && GameKeys.Down(KeyCode.Y) && stamina >= rollCost && rollClock <= 0 && dashClock <= 0)
            {
                rollClock = acrobat ? .56f : .34f;
                surge = direction.sqrMagnitude > .1f ? direction.normalized : pawn.forward;
                stamina -= rollCost;
                EmitNoise(new NoiseEvent(NoiseSource.Player,PlayerPosition+Vector3.up*.5f,28,.85f));
            }
            if (!Ring714Active && pressedR && (!armed||altR) && dashClock <= 0 && rollClock <= 0)
            {
                int cost = 28 - Level(Perk.Economy)*3;
                if (Level(Perk.Dash)==0) Notice($"Изучите рывок в ветви ловкости [{GameKeys.Label(KeyCode.J)}]");
                else if (Time.time<dashAt) Notice("Рывок пока недоступен");
                else if (!grounded) Notice("Рывок доступен на земле");
                else if (stamina >= cost)
                {
                    stamina -= cost;
                    dashAt = Time.time + 1.6f - .2f*Level(Perk.Economy);
                    damageGrace = Time.time + .2f;
                    surge = direction.sqrMagnitude > .1f ? direction.normalized : pawn.forward;
                    dashClock = .38f;
                    EmitNoise(new NoiseEvent(NoiseSource.Player,PlayerPosition+Vector3.up*.7f,36,1));
                }
                else Notice("Для рывка нужно " + cost + " выносливости");
            }
            if (GameKeys.Down(KeyCode.H))
            {
                if (Level(Perk.Pulse)==0) Notice($"Изучите импульс в ветви интеллекта [{GameKeys.Label(KeyCode.J)}]");
                else if (Time.time<pulseAt) Notice("Импульс заряжается · " + Mathf.CeilToInt(pulseAt-Time.time) + " с");
                else if (creativeMode || energy >= 25)
                {
                    energy -= 25;
                    pulseAt = Time.time + 6 - Level(Perk.Frequency)*.6f;
                    scanUntil = Mathf.Max(scanUntil,Time.time+7);
                    Pulse(9 + Level(Perk.Range)*2, 15 + Stat(2), 2.4f);
                }
                else Notice("Импульс требует 25 энергии");
            }

            bool takeoff=grounded&&!crouched&&GameKeys.Down(KeyCode.Space)&&stamina>7;
            if(takeoff)stamina-=7;
            var velocity=FootVelocity(direction,speed,grounded,takeoff,sprinting,dt);
            if(Ring714Active)velocity=Vector3.ClampMagnitude(velocity,speed);
            var strideStart=pawn.position;
            float strideDistance=MoveOnFoot(velocity,grounded,takeoff,sprinting,dt,recovered);
            var localTravel=pawn.InverseTransformDirection(pawn.position-strideStart);
            UpdateExpeditionLocomotion(new Vector2(localTravel.x,localTravel.z)/Mathf.Max(.001f,dt),
                controller.isGrounded&&!steepFoot,takeoff,crouched,dt);
            if (pawn.position.y < (Indoor ? -124 : -40) && !(world!=null && world.InMetroBore(pawn.position)))
            {
                Teleport(Indoor ? interior.Entrance : world.Base, yaw);
                strideDistance=0;
            }
            bool moving = direction.sqrMagnitude > .12f && grounded && strideDistance>.015f*dt;
            if (moving)
            {
                stepClock += dt * (sprinting ? 14 : crouched ? 6 : 9);
                if (stepClock >= Mathf.PI * 2)
                {
                    stepClock -= Mathf.PI * 2;
                    if(strideDistance>.002f)
                    {
                        RustStep(crouched ? .40f : sprinting ? .80f : .58f);
                        EmitNoise(NoiseEvent.Step(PlayerPosition+Vector3.up*.45f,crouched,sprinting));
                    }
                }
            }
            float sway = moving ? Mathf.Sin(stepClock) * (sprinting ? .038f : .017f) : 0;
            float eyeHeight = crouched ? .96f : 1.58f;
            if (rollClock > 0) eyeHeight -= .29f;
            bool runningOnGround=sprinting&&controller.isGrounded&&rollClock<=0&&dashClock<=0;
            UpdateFootCamera(dt,eyeHeight,sprinting?0:sway,runningOnGround,strideDistance);
            float climb=armed?RangedKick*(1.9f-.68f*RangedAimBlend):0;
            eye.transform.localRotation = Quaternion.Euler(pitch-climb,climb*rangedDrift*.24f,rollClock > 0 ? Mathf.Sin(rollClock * 7) * 17 : 0);
            UpdateHeldAction(dt,pressedR,altR);
            PoseHeldHand(HandMotion(dt,controller.isGrounded,strideDistance/Mathf.Max(.001f,dt)));
        }

        void UpdateHeldAction(float dt,bool pressedR,bool altR)
        {
            if(!noclipActive)UpdateTreeMark();
            ResolveHeldImpact(Time.time);
            bool placing=Supplies.Placeable(HeldSupply);
            bool rangedInHand=StepRanged(dt,Input.GetMouseButtonDown(0),Input.GetMouseButton(0)||testDrawHeld,
                Input.GetMouseButtonUp(0),Input.GetMouseButton(1)||testAimHeld,pressedR&&!altR);
            if(!noclipActive && (placing || blueprint>=-1))
            {
                if(placing && Input.GetMouseButtonDown(1) && impactAt<0)benchTurns=(benchTurns+1)%4;
                UpdateWorkbenchPreview();
                if(placing && (Input.GetMouseButtonDown(0) || GameKeys.Down(KeyCode.Q)))Strike();
                if(!placing && GameKeys.Down(KeyCode.Q))PlaceDevice();
            }
            else HideWorkbenchPreview();
            if(placing || rangedInHand)return;
            if(HeldSupply==Supplies.Stone && !noclipActive &&
                (Input.GetMouseButton(0)||Input.GetMouseButton(1)) && TryKindle())return;
            if(Input.GetMouseButtonDown(0) || (SwingClip(HeldSupply) && Input.GetMouseButton(0)))Strike();
        }

        void PlaceDevice()
        {
            if (Indoor) { Notice("Разверните прибор на открытой площадке Зоны"); return; }
            int cost = blueprint < 0 ? 6 : 4;
            if (!creativeMode && (state.pack[6] < cost || state.pack[1] == 0)) { Notice("Требуются детали ×" + cost + " и батарея"); return; }
            if(!PlacementSite(-2,out var point,out var facing))
            {
                Notice("Для прибора нужна свободная ровная поверхность");
                return;
            }
            var device = new FieldDevice { position = point, yaw=facing.eulerAngles.y, department = blueprint };
            if (!creativeMode)
            {
                Spend("scrap", cost);
                Spend("cell", 1);
            }
            state.devices.Add(device);
            world.Register(device);
            blueprint = -2;HideWorkbenchPreview();
            Notice("Полевой прибор установлен");
            Sound("relay");
        }

        float biteBleed;

        void Status(float dt)
        {
            rollClock = Mathf.Max(0, rollClock - dt);
            dashClock = Mathf.Max(0, dashClock - dt);
            hitFlash = Mathf.Max(0, hitFlash - dt * 1.8f);
            blackout = Mathf.Max(0, blackout - dt);
            flashlightBuzz = Mathf.Max(0, flashlightBuzz - dt);
            adrenaline = Mathf.Max(0, adrenaline - dt);
            if(!creativeMode&&biteBleed>0)
            {
                health-=Mathf.Min(biteBleed,dt);
                biteBleed=Mathf.Max(0,biteBleed-dt);
            }
            health=Mathf.Min(MaxHealth,health);
            nightVision=Mathf.Max(0,nightVision-dt);
            if(phaseDelay>0)
            {
                phaseDelay-=dt;
                if(phaseDelay<=0) PhaseStep();
            }
            boost = Mathf.Max(0, boost - dt);
            protection = Mathf.Max(0, protection - dt);
            invisible = Mathf.Max(0, invisible - dt);
            blinkClock = Mathf.Max(0, blinkClock - dt);
            TickFlashlight(dt);
            TickCampfireContact(dt);
            RestAtFire(dt);
            if(!creativeMode&&state.mushroomPoisonRemaining>0){
                float elapsed=Mathf.Min(dt,state.mushroomPoisonRemaining);
                state.mushroomPoisonRemaining=Mathf.Max(0,state.mushroomPoisonRemaining-elapsed);
                health-=elapsed*1.1f;
                recoveryAt=Mathf.Max(recoveryAt,Time.time+4);
            }
            TickInteractiveScp(dt);
            TickInteractiveB(dt);
            TickSleep966Exposure(dt);
            energy = Mathf.Min(MaxEnergy, energy + dt * (2.25f + Stat(2) * .36f) * (1 - trauma[0] * .68f)*Sleep966Recovery);
            if (!creativeMode && infection > 0)
            {
                infection -= dt;
                health -= dt * .54f;
            }
            else if (Time.time >= recoveryAt && cardiacAt<0 && health>0)
                health=Mathf.Min(MaxHealth,health + dt*.25f*state.ranks[0]);
            if(creativeMode&&cardiacAt>=0)cardiacAt+=dt;
            else if (cardiacAt >= 0 && Time.time - cardiacAt > 120) health -= dt * 1.04f;
            if (Encounter.Creatures.Exists(value => value != null && value.HitPoints > 0 && value.Code == "173" &&
                (value.Position - pawn.position).sqrMagnitude < 27 * 27))
            {
                blinkLeft -= dt;
                if (blinkLeft <= 0) Blink();
            }
            else blinkLeft = 7;

            if (hazardAt < Time.time)
            {
                hazardAt = Time.time + .2f;
                int count = Physics.OverlapSphereNonAlloc(pawn.position + Vector3.up * .32f, .34f, hazards,
                    1 << HazardLayer, QueryTriggerInteraction.Collide);
                for (int i = 0; i < count; i++)
                {
                    var area = hazards[i].GetComponent<HazardArea>();
                    if (area != null && (!area.CanCrouch || !crouched)) Damage(area.Damage * .2f, area.CanCrouch ? 3 : -1);
                }
            }
            if (health <= 0) Lose();
        }

        void Blink()
        {
            blinkClock = .29f;
            blinkLeft = 7;
        }

        float impactAt=-1f;
        int swingItem=-1;
        void ResetStrike()
        {
            pendingFire=null;impactAt=-1f; swingItem=-1; CancelHeldSwing(); CancelRanged();
        }
        void Strike()
        {
            if (Frozen || RangedCatalog.IsWeapon(HeldSupply) || impactAt>=0 || Time.time < meleeAt) return;
            pendingFire=null;
            swingItem=HeldSupply;
            bool melee=swingItem<0 || swingItem==Supplies.Hatchet || Supplies.Knife(swingItem);
            if(melee && stamina<7)return;
            float duration=swingItem==Supplies.Hatchet?.70f:Supplies.Knife(swingItem)?.48f:swingItem<0?.58f:swingItem==Supplies.Flashlight?.34f:.74f;
            meleeAt=Time.time+duration;
            impactAt=Time.time+duration*HeldContactPhase(swingItem);
            if(melee) stamina-=7;
            if(Supplies.Knife(swingItem))Sound("swish",.49f);
            BeginHeldSwing(duration);
        }
        void ResolveHeldImpact(float now)
        {
            if(impactAt<0) return;
            if(swingItem!=HeldSupply || Frozen){ResetStrike();return;}
            if(now<impactAt) return;
            impactAt=-1;
            if(Supplies.Placeable(swingItem)){
                if(!noclipActive){
                    if(swingItem==Supplies.Workbench)PlaceWorkbench();
                    else PlaceHearth(swingItem);
                }
                return;
            }
            if(swingItem==Supplies.Stone && pendingFire!=null){StrikeFlint(Input.GetMouseButton(0)||Input.GetMouseButton(1),Random.value);return;}
            if(swingItem>=0 && swingItem!=Supplies.Hatchet && !Supplies.Knife(swingItem))
            {
                if(UsableInPack(swingItem) || swingItem==Supplies.Flashlight)UseHeldSupply();
                // Materials / station tools are inspected without consuming stock or assigning melee damage.
                return;
            }
            bool knife=Supplies.Knife(swingItem);
            bool connected=MeleeTrace(out var strike);
            if(connected){var prop=strike.collider.GetComponentInParent<PropAudioBinder>();if(prop)prop.Hit(strike.point);}
            if(connected&&HitFactionCollider(strike.collider,(knife?KnifePower(swingItem):14+(swingItem==Supplies.Hatchet?10:0))+Stat(0)*3,PlayerPosition)){
                if(knife)BladeContact(strike);else Spatial("thud",strike.point,.48f,10);return;
            }
            if(connected && strike.collider.TryGetComponent<WildlifeHitbox>(out var animal)){
                if(knife)BladeContact(strike);
                else Spatial("thud",strike.point,.48f,10);
                float power=knife?KnifePower(swingItem):14+(swingItem==Supplies.Hatchet?10:0);
                HitWildlife(strike.collider,power+Stat(0)*3,PlayerPosition,knife||swingItem==Supplies.Hatchet);
                return;
            }
            if(swingItem==Supplies.Hatchet && !noclipActive && ChopTree()) return;
            Creature targetCreature=connected?strike.collider.GetComponentInParent<Creature>():null;
            if(knife){
                if(!targetCreature || targetCreature.HitPoints<=0 || targetCreature.Minion)return;
                BladeContact(strike);
            }
            else targetCreature=BestCreature(2.35f,.77f);
            if (targetCreature == null) return;
            if(swingItem<0) fistContact=true;
            float contactDamage=12+Stat(0)*3+Level(Perk.Might)*4;
            if(swingItem==Supplies.Hatchet)contactDamage+=8;
            if(knife)contactDamage+=KnifePower(swingItem)-12;
            float dealt=(rageLeft>0 && targetCreature==rageTarget?2:1)*contactDamage*(1-trauma[2]*.62f);
            if(!targetCreature.Stage5DamageIfBoss(dealt,Stage5Damage.Contact))
                targetCreature.HitPoints=Mathf.Max(0,targetCreature.HitPoints-dealt);
            if(knife)targetCreature.RetreatUntil=Time.time+1.6f;
            if(knife || swingItem==Supplies.Hatchet)targetCreature.Knockback(pawn.position);
            if (targetCreature.Code != "096") targetCreature.Stun = Mathf.Max(targetCreature.Stun, .32f);
            if (targetCreature.Code == "049-2") Spatial("patient_hurt"+Random.Range(0,2),targetCreature.Position,.8f,13);
            if(targetCreature.Code!="049-2")Spatial("beast",targetCreature.Position,.48f,14);
            if(!knife)Sound("thud",.56f);
        }

        Creature BestCreature(float range, float aim)
        {
            Creature best = null;
            float distance = range;
            if (Encounter == null) return null;
            foreach (var creature in Encounter.Creatures)
            {
                if (creature == null || creature.HitPoints <= 0 || creature.Minion || !creature.gameObject.activeInHierarchy) continue;
                float length = Vector3.Distance(creature.Position, pawn.position);
                if (length >= distance || !CanSee(creature.Eyes, aim)) continue;
                best = creature;
                distance = length;
            }
            return best;
        }

        void Pulse(float radius, float damage, float stun)
        {
            Sound("clang", .85f);
            hitFlash = .37f;
            if (Encounter == null) return;
            foreach (var creature in Encounter.Creatures)
            {
                if (creature == null || creature.HitPoints <= 0 || creature.Minion || Vector3.Distance(creature.Position, pawn.position) > radius) continue;
                if (!Interior.Clear(creature.Position,PlayerPosition)) continue;
                if(!creature.Stage5DamageIfBoss(damage,Stage5Damage.Pulse))creature.HitPoints -= damage;
                if(damage>0) creature.Knockback(PlayerPosition);
                creature.Stun = Mathf.Max(creature.Stun, stun);
            }
        }

        internal void CreatureDown(Creature creature)
        {
            if(creature.Code=="049-2"&&!string.IsNullOrEmpty(creature.RosterPatientKey))
                RecordRosterPatient(creature.RosterPatientKey,2);
            Discover(creature.Code);
            if (creature.Code == "243") return;
            int item = activations.ContainsKey("blade-charge") && activations["blade-charge"] > Time.time ? 8 : 7;
            if(Receive(Supplies.Id[item])>0)Notice("Собрано · "+Supplies.Name[item]);
        }

        internal void CreatureAttack(string code, float amount,Vector3 attacker)
        {
            if (creativeMode || rollClock > .08f || Time.time < damageGrace || panel == Panel.Lost) return;
            if (code != "173" && code != "096" && Stat(1) >= 5 && Level(Perk.Parry)>0 &&
                stamina >= 8 && Time.time > parryAt && Random.value < Mathf.Min(.5f,.045f * Stat(1)))
            {
                stamina -= 8;
                parryAt = Time.time + 4;
                Pulse(2.5f, 9, 1);
                Notice("Парирование");
                return;
            }
            if (code == "049" || code == "049-2") infection = 115;
            if (code == "020" || code == "008") infection = 85;
            if (code == "2521" || code == "966") energy = Mathf.Max(0, energy - 18);
            if (code == "548") stamina = Mathf.Max(0, stamina - 17);
            if (code == "280")
            {
                flashlightBuzz = 2.4f;
                blinkClock = .16f;
            }
            if (code == "106" && location != Location.Pocket && health < MaxHealth * .7f)
            {
                pendingPocket = true;
                return;
            }
            Vector3 impulse = PlayerPosition-attacker;
            impulse.y = 0;
            recoil = impulse.normalized * 3.45f * (1-Level(Perk.Anchor)*.25f);
            float before=health;
            Damage((protection > 0 ? amount * .48f : amount) * (1-Level(Perk.Armor)*.07f), Random.Range(0, trauma.Length));
            if(health<=0)RustMarkFatal("Атака SCP-"+code);
            if(code=="939" && health<before && health>0)
            {
                biteBleed=5;
                Notice("Укус · кровотечение. Используйте бинт или аптечку.");
            }
        }

        bool pendingPocket;

        void Damage(float amount, int region)
        {
            if (creativeMode || passengerRiding || Time.time < damageGrace) return;
            amount=Ring714Damage(amount);
            health -= amount;
            recoveryAt = Time.time + 11;
            hitFlash = Mathf.Min(1, hitFlash + amount * .045f);
            if (region >= 0) trauma[region] = Mathf.Clamp01(trauma[region] + amount * .014f);
        }

        void Lose(bool voluntary=false)
        {
            if(creativeMode){if(!voluntary)return;creativeMode=false;}
            ResetInteractiveBTransient();
            ResetSleep966();
            ResetInteractiveScpOnLoss();
            if(passengerRiding) ResetPassenger(true);
            if(driving) ExitVehicle(true);
            if(noclipActive) SetNoclip(false);
            health = 0;
            Sound("clang", .5f);
            Open(Panel.Lost);
            QueueSurvivalRespawn();
        }

        bool Spend(string id, int amount)
        {
            int slot = Supplies.Slot(id);
            if (slot < 0 || state.pack[slot] < amount) return false;
            state.pack[slot] -= amount;
            return true;
        }

        bool Require(string id, int amount)
        {
            if (Spend(id, amount)) return true;
            Notice("Требуется · " + Supplies.Name[Supplies.Slot(id)] + " ×" + amount);
            return false;
        }

        int Receive(string id, int amount = 1)
        {
            int slot=Supplies.Slot(id);
            if(slot<0 || amount<=0)return 0;
            RangedCatalog.EnsureStorage(state);
            int added=Math.Min(PackAcceptable(slot),amount);
            if(added<=0){Notice(RangedCatalog.IsWeapon(slot) && state.pack[slot]>0?"Такой предмет уже есть в рюкзаке.":"В рюкзаке нет места.");return 0;}
            state.pack[slot]+=added;
            Notice("Получено · "+Supplies.Name[slot]+" ×"+added);
            return added;
        }

        bool ClaimExhibitSupply(string key,string id,int amount=1)
        {
            if(collected.Contains(key))return false;
            if(!CanReceiveAll(id,amount)){Notice("В рюкзаке нет места.");return false;}
            if(Receive(id,amount)!=amount)return false;
            collected.Add(key);
            return true;
        }

        void UseSupply(int slot)
        {
            if (slot < 0 || slot >= Supplies.Id.Length) return;
            string id = Supplies.Id[slot];
            if (state.pack[slot] == 0) { Notice("Запас исчерпан"); return; }
            if (slot <= 2 && slot != 1 && cardiacAt >= 0) { Notice("Нужна сыворотка · лечение заблокировано"); return; }
            switch (id)
            {
                case "scp714": Notice("SCP-714: удерживайте "+GameKeys.Label(KeyCode.E)+" в активной руке"); return;
                case "hatchet": Notice("Наведите на ствол и нажмите ЛКМ"); return;
                case "kit":
                    biteBleed=0;
                    health = Mathf.Min(MaxHealth, health + 47);
                    Array.Clear(trauma, 0, trauma.Length);
                    break;
                case "cell":
                    if(state.pack[Supplies.Flashlight]<=0){Notice("В рюкзаке нет фонаря");return;}
                    battery = Mathf.Min(100, battery + 52);
                    break;
                case "bandage":
                    biteBleed=0;
                    int worst = 0;
                    for (int i = 1; i < trauma.Length; i++)
                        if (trauma[i] > trauma[worst]) worst = i;
                    trauma[worst] = Mathf.Max(0, trauma[worst] - .65f);
                    health = Mathf.Min(MaxHealth, health + 15 + 5*Level(Perk.Care));
                    break;
                case "serum":
                    infection = 0;
                    cardiacAt = -1;
                    state.doses.Clear();
                    break;
                case "adrenaline":
                    if(creativeMode){adrenaline=120;break;}
                    long now = DateTime.UtcNow.Ticks;
                    state.doses.RemoveAll(ticks => now - ticks >= TimeSpan.FromHours(2).Ticks);
                    state.doses.Add(now);
                    adrenaline=120;
                    if (state.doses.Count>3) state.doses.RemoveRange(0,state.doses.Count-3);
                    if (state.doses.Count >= 3)
                    {
                        cardiacAt = Time.time;
                        Notice("Передозировка · сердечная недостаточность");
                    }
                    else
                    {
                        stamina = MaxStamina;
                    }
                    break;
                case "food":
                    stamina = Mathf.Min(MaxStamina, stamina + 38);
                    if (cardiacAt < 0) health = Mathf.Min(MaxHealth, health + 9);
                    break;
                case "berries":
                    stamina=Mathf.Min(MaxStamina,stamina+12);
                    if(cardiacAt<0)health=Mathf.Min(MaxHealth,health+3);
                    break;
                case "mushroom":
                    stamina=Mathf.Min(MaxStamina,stamina+9);
                    // The raw risk is a private gameplay roll, never an externally
                    // distinguishable world variant or separate "toxic" inventory ID.
                    float duration=SurvivalRulesFix15.RawMushroomPoison(Random.value,creativeMode,false);
                    if(duration>0){
                        state.mushroomPoisonRemaining=Mathf.Max(state.mushroomPoisonRemaining,duration);
                        Notice("Тошнота · лучше передохнуть");
                    }else if(cardiacAt<0)health=Mathf.Min(MaxHealth,health+2);
                    break;
                case "cooked_mushroom":
                    stamina=Mathf.Min(MaxStamina,stamina+24);
                    if(cardiacAt<0)health=Mathf.Min(MaxHealth,health+6);
                    energy=Mathf.Min(MaxEnergy,energy+3);
                    break;
                case "roast":
                    stamina=Mathf.Min(MaxStamina,stamina+75);
                    if(cardiacAt<0)health=Mathf.Min(MaxHealth,health+25);
                    energy=Mathf.Min(MaxEnergy,energy+12);
                    break;
                case "cooked_meat":
                    stamina=Mathf.Min(MaxStamina,stamina+52);
                    if(cardiacAt<0)health=Mathf.Min(MaxHealth,health+17);
                    break;
                case "glue":
                    Pulse(4.5f, 0, 6);
                    break;
                case "cap":
                    if (!state.clearance[1]) { Notice("Требуется допуск «Оптика»"); return; }
                    invisible = 20;
                    break;
                default:
                    Notice("Используется у станций и экспонатов");
                    return;
            }
            state.pack[slot]--;
            Sound("page", .45f);
        }

        void InteractionInput(float dt)
        {
            if (pendingPocket)
            {
                pendingPocket = false;
                if(location==Location.Anomaly1499){Remove1499();return;}
                MoveTo(Location.Pocket, "106");
                return;
            }

            bool pressing = GameKeys.Held(KeyCode.F) || GameKeys.Held(KeyCode.G);
            bool pressed = GameKeys.Down(KeyCode.F) || GameKeys.Down(KeyCode.G);
            var aim=FindInteraction();
            if(aim!=null && aim.Kind==ActionKind.DroppedItem && !DropInLineOfSight(aim))aim=FindInteraction(false);
            // One target per press: a visible dropped object consumes the interaction.
            // Never activate a second target (e.g. a door) behind the pickup.
            AdvanceInteraction(aim,pressed,pressing,dt);
        }

        void AdvanceInteraction(Interaction aimed,bool pressed,bool pressing,float dt)
        {
            target=aimed;
            if (holding != null && (holding != target || !pressing))
            {
                holding = null;
                interactionTime = 0;
            }
            if (target == null) return;
            if (pressed)
            {
                if (target.Hold <= 0)
                {
                    Activate(target);
                    return;
                }
                holding = target;
                interactionTime = 0;
            }
            if (holding != null && pressing)
            {
                interactionTime += dt * (1 + (Stat(2) - 2) * .055f);
                if (interactionTime >= holding.Hold)
                {
                    var used = holding;
                    holding = null;
                    interactionTime = 0;
                    Activate(used);
                }
            }
        }

        readonly RaycastHit[] interactionPassThrough=new RaycastHit[28];
        Interaction FindInteraction(bool allowDropped=true)
        {
            const int mask=(1<<HoldLayer)|(1<<8);
            var ray=new Ray(eye.transform.position,eye.transform.forward);
            if(!Physics.Raycast(ray,out var hit,3.55f,mask,QueryTriggerInteraction.Collide))return null;
            var first=hit.collider.GetComponent<Interaction>();
            if(allowDropped && first!=null && first.Kind!=ActionKind.DroppedItem){var shaft=ArrowFocusBehindPrompt(ray);if(shaft)return shaft;}
            if(allowDropped || first==null || first.Kind!=ActionKind.DroppedItem)return first;
            int n=Physics.RaycastNonAlloc(ray,interactionPassThrough,3.55f,mask,QueryTriggerInteraction.Collide);
            if(n==interactionPassThrough.Length)return null;
            float closest=float.PositiveInfinity;Interaction selected=null;
            for(int i=0;i<n;i++){
                var pass=interactionPassThrough[i];
                if(pass.distance>=closest)continue;
                var action=pass.collider.GetComponent<Interaction>();
                if(action!=null && action.Kind==ActionKind.DroppedItem)continue;
                closest=pass.distance;selected=action; // A solid wall still blocks a door behind it.
            }
            return selected;
        }

        void Activate(Interaction action)
        {
            switch (action.Kind)
            {
                case ActionKind.ExpandedScpAccess:
                    ActivateExpandedScp(action);break;
                case ActionKind.Reclamation:
                    ActivateReclamation(action);break;
                case ActionKind.ContainmentStation:
                    if(relayDown||blackout>0){Notice("Щит обесточен");break;}
                    if(action.Code=="096")Notice(interior.Read096Panel());
                    else { OpenResearchFeeds();int channel=interior.Feeds.FindIndex(f=>f.Label.StartsWith(action.Code));if(channel>=0)feedIndex=channel; }
                    break;
                case ActionKind.FactionContact:
                    ActivateFactionContact(action);break;
                case ActionKind.StorageDepotAccess:
                    ActivateStorageDepot(action);break;
                case ActionKind.DroppedItem:
                    TryPickDropped(action);
                    break;
                case ActionKind.DungeonEnter:
                    EnterDungeon(action);
                    break;
                case ActionKind.UrbanDoor:
                    ActivateBranchDoor(action);
                    break;
                case ActionKind.DungeonDoor:
                    if(action.Door!=null && !action.Door.Open){action.Door.Open=true;}
                    break;
                case ActionKind.HouseCrate:
                    OpenHouseCrate(action);
                    break;
                case ActionKind.TrainDoor:
                    BeginPassengerRide(action);
                    break;
                case ActionKind.MetroEntrance: EnterMetro(action); break;
                case ActionKind.MetroSchedule: OpenMetroKiosk(action); break;
                case ActionKind.MetroBoard: BoardMetro(action); break;
                case ActionKind.MetroExit: ExitMetro(); break;
                case ActionKind.MetroLift: UseDeepMetroLift(action); break;
                case ActionKind.Vehicle:
                    ResetSprintCamera(); EnterVehicle(action);
                    break;
                case ActionKind.Enter:
                    if (action.Code == "retail") {
                        MoveTo(world.IsAnomalousShop(action.Key) ? Location.Store : Location.Retail, action.Key);
                        break;
                    }
                    var site = (SiteKind)action.Variant;
                    if(site==SiteKind.Laboratory&&action.GetComponentInParent<ResearchBlock>() is ResearchBlock block){
                        OpenResearchBlock(block);
                        break;
                    }
                    MoveTo(site == SiteKind.Store ? Location.Store : site == SiteKind.Factory ? Location.Factory : Location.Laboratory, action.Key);
                    break;
                case ActionKind.Exit:
                    Leave();
                    break;
                case ActionKind.LowerLevel:
                    if (!Array.Exists(state.clearance, value => value))
                    {
                        Notice("Для доступа на B2 нужна запись хотя бы одного отдела");
                        break;
                    }
                    MoveTo(Location.Wing, action.Key);
                    break;
                case ActionKind.Freight:
                    if(!ExpandedScpCanFreight())break;
                    MoveTo(Location.Vault, action.Key + "/vault");
                    break;
                case ActionKind.Keypad:
                    if (interior.Alarm) Notice("Тревога · дождитесь сброса");
                    else if (relayDown || blackout > 0) Notice("Восстановите питание у входа на B1");
                    else
                    {
                        codeBuffer = "";
                        Open(Panel.Keypad);
                    }
                    break;
                case ActionKind.Release:
                    interior.UnlockVault(true);
                    Sound("relay");
                    Notice("Аварийный выпуск · шлюз открыт на 12 секунд");
                    break;
                case ActionKind.Note:
                    if (!state.notes.Contains(action.Variant))
                    {
                        state.notes.Add(action.Variant);
                        AwardExperience(30);
                    }
                    journalPage = action.Variant + 1;
                    journalScroll = Vector2.zero;
                    Sound(action.Variant == 10 ? "cry" : "page");
                    Open(Panel.Journal);
                    break;
                case ActionKind.Gather:
                    Gather(action);
                    break;
                case ActionKind.Stove:
                    UseStove(action);
                    break;
                case ActionKind.Newspaper:
                    OpenNewspaper(action.Variant);
                    break;
                case ActionKind.Supply:
                    if(action.Item!="berries"){OpenSupplyCrate(action);break;}
                    goto case ActionKind.Sample;
                case ActionKind.Sample:
                    if(collected.Contains(action.Key)){Notice("Здесь уже пусто");break;}
                    if(ClaimExhibitSupply(action.Key,action.Item,action.Item=="scrap"||action.Item=="berries"?3:1))
                    {
                        if(action.Item=="berries"){
                            action.gameObject.SetActive(false);Sound("forage_berries",.65f);
                        }else {Discover(action.Code);Sound("page");}
                    }
                    break;
                case ActionKind.ArchiveRecord:
                    OpenResearchTerminal(action.Code);
                    break;
                case ActionKind.Camera:
                    if (Indoor && (relayDown || blackout > 0)) { Notice("Камера обесточена · реле во входном коридоре"); break; }
                    if (state.clearance[action.Variant]) { Notice("Запись этого отдела уже расшифрована"); break; }
                    if (!tapes.Add(action.Variant)) { Notice("Запись уже в планшете"); break; }
                    Notice(Indoor ? "Запись получена · прочитайте её у терминала напротив" :
                        "Запись получена · " + Interior.Departments[action.Variant]);
                    Sound("relay");
                    break;
                case ActionKind.Station:
                    OpenResearchTerminal(null);
                    break;
                case ActionKind.Door:
                    if (action.Door.Open) break;
                    if (!state.clearance[action.Variant]) { Notice("Закрыто · нужен допуск «" + Interior.Departments[action.Variant] + "»"); break; }
                    if (relayDown || blackout > 0) { Notice("Шлюз обесточен"); break; }
                    if(PersistExpandedScpLabDoor(action))action.Door.Open = true;
                    break;
                case ActionKind.Relay:
                    relayDown = false;
                    blackout = 0;
                    Notice("Питание восстановлено");
                    Sound("relay");
                    break;
                case ActionKind.Workbench:
                    machine = action.Code=="tier1" ? action : null;
                    Open(Panel.Workbench);
                    break;
                case ActionKind.Dispatch:
                    Dispatch();
                    break;
                case ActionKind.Exhibit:
                    UseExhibit(action);
                    break;
            }
        }

        void Upload()
        {
            if (Indoor && (relayDown || blackout > 0)) { Notice("Терминал обесточен"); return; }
            if (tapes.Count == 0){Notice($"Нет записей · удерживайте {GameKeys.Label(KeyCode.F)} у камеры");return;}
            int learned = 0;
            foreach (int record in tapes)
            {
                if (state.clearance[record]) continue;
                state.clearance[record] = true;
                state.points++;
                AwardExperience(175);
                learned++;
            }
            tapes.Clear();
            if (learned > 0) Notice(AccessLevel==1 ? $"Допуск открыт · лифт B2 в архиве на 4-м этаже · записи [{GameKeys.Label(KeyCode.L)}]" :
                "Новые допуски " + learned + "  ·  Очки навыка +" + learned);
            else Notice("Записи сверены с архивом");
            Sound("page");
        }

        void Dispatch()
        {
            if(lanGuestWorld){Notice("Контрольная точка принадлежит хозяину мира");return;}
            int load = state.pack[7];
            bool ready = !state.submittedTape && state.notes.Contains(10);
            if (ready) state.submittedTape = true;
            state.secured += load;
            state.pack[7] = 0;
            state.found = new System.Collections.Generic.List<string>(collected);
            state.known = new System.Collections.Generic.List<string>(known);
            if (!WriteCurrentCheckpoint())
            {
                state.pack[7] = load;
                state.secured -= load;
                if (ready) state.submittedTape = false;
                Notice("Не удалось записать контрольную точку");
                return;
            }
            biteBleed=0;
            health = MaxHealth;
            stamina = MaxStamina;
            energy = MaxEnergy;
            battery = 100;
            Notice(load > 0 ? "Экспедиция сохранена · сдано образцов " + load : "Контрольная точка сохранена");
            Sound("relay");
            if (ready) Notice("Отчёт передан. Выживание продолжается.");
        }

        void UseExhibit(Interaction item)
        {
            if(TryInteractiveScpB(item))return;
            if(TryInteractiveScp(item))return;
            Discover(item.Code);
            if(item.Variant==1 && (item.Code=="155" || item.Code=="261"))
            {
                Notice("SCP-"+item.Code+" · оборвана шина питания. Досье в планшете.");
                return;
            }
            activations.TryGetValue(item.Key, out int uses);
            switch (item.Code)
            {
                case "063":
                    if(collected.Contains(item.Key))Notice("Щётка очистила поверхность");
                    else ClaimExhibitSupply(item.Key,"scrap",3);
                    break;
                case "077":
                    if (uses > 0 && GameKeys.Held(KeyCode.LeftShift))
                    {
                        if(!creativeMode)infection = 70;
                        Notice("Срабатывание рун · заражение");
                    }
                    else Notice("Руническая последовательность обновлена");
                    break;
                case "090":
                    if ((uses + 1) % 5 == 0)
                    {
                        blackout = 23;
                        interior.SpawnAt(item.transform.position + new Vector3(0, -1.05f, 1.1f), "280");
                        Notice("SCP-090 · сеть временно погасла");
                    }
                    else Notice("Фаза матрицы " + ((uses + 1) % 5) + " / 5");
                    break;
                case "094":
                    if (Spend("scrap", 1)) Notice("Деталь исчезла за горизонтом");
                    else Notice("SCP-094 · не приближайтесь к ядру");
                    break;
                case "117":
                    if(ClaimExhibitSupply(item.Key,"multitool"))Damage(4,2);
                    break;
                case "141":
                    marked = BestCreature(10, -.25f);
                    markUntil = Time.time + 18;
                    Notice(marked != null ? "Другие существа реагируют на отмеченную цель" : "Нет цели поблизости");
                    break;
                case "155":
                    if (Require("scrap", 1)) { boost = 22; Notice("Двигательный цикл ускорен"); }
                    break;
                case "158":
                    var nearby = BestCreature(7, -.5f);
                    if (nearby != null && nearby.Stun <= 0)
                    {
                        nearby.Stun = 8;
                        Receive("soul");
                    }
                    else Notice("Нет подходящей цели");
                    break;
                case "159":
                    if (wardUntil > Time.time) { wardUntil = 0; Notice("OPEN · защита отключена"); }
                    else { wardUntil = Time.time + 55; ward = item.transform.position; Notice("CLOSED · область защищена"); }
                    break;
                case "167":
                    MoveTo(Location.Maze, item.Key);
                    break;
                case "170":
                    ClaimExhibitSupply(item.Key,"glue");
                    break;
                case "176":
                case "179":
                    scanUntil = Time.time + 22;
                    Notice("Контуры существ выведены на визор");
                    break;
                case "183":
                    Notice("Тонкие нити · двигайтесь пригнувшись");
                    break;
                case "195":
                    ClaimExhibitSupply(item.Key,"sample");
                    break;
                case "212":
                    if (state.operations >= 2) { Notice("Лимит операций достигнут"); break; }
                    if (!Require("sample", 2)) break;
                    state.operations++;
                    trauma[0] = trauma[2] = .8f;
                    Notice("Имплант установлен · максимальное здоровье повышено");
                    break;
                case "216":
                    PrepareLocker(item.Key);
                    goto case "294";
                case "294":
                case "914":
                    machine = item;
                    Open(Panel.Workbench);
                    break;
                case "233":
                    energy = Mathf.Min(MaxEnergy, (Mathf.Floor(energy / 23) + 1) * 23);
                    Notice("Энергия округлена к следующему кратному 23");
                    break;
                case "243":
                    if (Require("scrap", 5))
                    {
                        interior.SpawnAt(item.transform.position + new Vector3(0, -.99f, .9f), "243");
                        Notice("Рой вышел из контейнера");
                    }
                    break;
                case "259":
                    PhaseStep();
                    break;
                case "301":
                    if (phaseDelay>0) break;
                    invisible = 3.5f;
                    phaseDelay = Random.Range(1.05f,2.95f);
                    Notice("Потеря синхронизации · фазовый сдвиг");
                    break;
                case "261":
                    string[] vending={"food","cell","adrenaline","glue"};
                    string purchase=vending[(int)(Time.time/10)%vending.Length];
                    if(PackAcceptable(Supplies.Slot(purchase),state.pack[6]==1?1:0)<1){Notice("В рюкзаке нет места.");break;}
                    if(Require("scrap",1))Receive(purchase);
                    break;
                case "268":
                    ClaimExhibitSupply(item.Key,"cap");
                    break;
                case "287":
                    if (Require("scrap", 1))
                    {
                        activations["blade-charge"] = Mathf.CeilToInt(Time.time + 30);
                        Notice("Заряд клинка · добыча душ в течение 30 секунд");
                    }
                    break;
                case "288":
                    if (creativeMode || energy >= 13)
                    {
                        energy -= 13;
                        protection = 28;
                        Notice("Кольцо замкнуло полевой контур");
                    }
                    else Notice("Требуется 13 энергии");
                    break;
                case "343":
                    if (cardiacAt < 0) health = MaxHealth;
                    infection = 0;
                    Notice("Показатели стабилизированы");
                    break;
                case "3008":
                    if(world.HasHiddenShops) Notice("Архивная улика: последнее свидетельство поступило из городского магазина. Адрес не установлен.");
                    else MoveTo(Location.Store, item.Key);
                    break;
            }
            activations[item.Key] = uses + 1;
        }

        void PhaseStep()
        {
            for (int i = 0; i < 14; i++)
            {
                Vector3 test = pawn.position + pawn.right * Random.Range(-7f, 7f) + pawn.forward * Random.Range(-12f, 12f);
                if (!Physics.Raycast(test + Vector3.up * .55f, Vector3.down, out var hit, 1,
                    1 << 8, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < .8f) continue;
                Vector3 basePoint = hit.point + Vector3.up * .025f;
                if (Physics.CheckCapsule(basePoint + Vector3.up * .36f, basePoint + Vector3.up * 1.52f,
                    .34f, 1 << 8, QueryTriggerInteraction.Ignore)) continue;
                Teleport(basePoint, yaw);
                Notice("Фазовый сдвиг завершён");
                return;
            }
            Notice("Свободная точка для сдвига не найдена");
        }
    }
}
