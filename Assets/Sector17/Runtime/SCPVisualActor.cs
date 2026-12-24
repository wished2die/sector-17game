using UnityEngine;

namespace Sector17
{
    /// <summary>Playback-only component. Animator root motion and physics never drive the actor;
    /// existing gameplay code supplies motion flags and attack events, with no Update allocations.</summary>
    public sealed class SCPVisualActor : MonoBehaviour
    {
        // Written by the Editor importer on the actual prefab, not inferred from arbitrary scene names.
        public Animator animator;
        public AudioSource footSource;
        public AudioSource voiceSource;
        public bool hasIdle, hasWalk, hasRun, hasAttack;
        public string sourceCode;
        SCPVisualRegistry.Entry data;
        static readonly int idle = Animator.StringToHash("Base Layer.Idle");
        static readonly int walk = Animator.StringToHash("Base Layer.Walk");
        static readonly int run = Animator.StringToHash("Base Layer.Run");
        static readonly int attack = Animator.StringToHash("Base Layer.Attack");
        int state;
        float attackUntil, nextStep, nextVoice;
        int steps, voices, attacks;
        public bool HasVoice => HasClips(data?.voiceSounds);
        public bool HasFootsteps => HasClips(data?.stepSounds);
        public bool Valid { get; private set; }
        public string ActiveState { get; private set; }
        static bool HasClips(AudioClip[] clips) => clips != null && clips.Length > 0 && clips[0];

        internal bool Initialize(SCPVisualRegistry.Entry entry, float height, int layer)
        {
            if(entry == null || entry.code != sourceCode || entry.modelHeight <= 0 || !footSource || !voiceSource) return false;
            bool mesh = false;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh && skin.sharedMesh.vertexCount > 0) mesh = true;
                else if (renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh && filter.sharedMesh.vertexCount > 0) mesh = true;
            }
            if (!mesh || entry.animated && (!animator || !animator.runtimeAnimatorController || !hasWalk)) return false;
            // An imported visual is never allowed to add another collision body.
            if (GetComponentInChildren<Collider>(true) || GetComponentInChildren<Rigidbody>(true)) return false;
            data = entry;
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            // Preserve the established collider height even for test-spawned creatures without a profile.
            transform.localScale = Vector3.one * Mathf.Clamp(height / entry.modelHeight, .6f, 1.4f);
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            if (animator) { animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms; }
            nextStep = Time.time;
            nextVoice = Time.time + 1.5f;
            Valid = true;
            SetMotionState(false, false, 0, true);
            return true;
        }

        void SetState(int target, string label, float rate, bool immediate = false, float offset = 0f)
        {
            if (!animator || !animator.enabled || !animator.HasState(0, target)) return;
            if (state != target || immediate)
            {
                if(immediate) animator.Play(target, 0, offset);
                else animator.CrossFadeInFixedTime(target, .12f, 0, offset);
                state = target;
                ActiveState = label;
            }
            ActiveState = label;
            animator.speed = rate;
        }
        void SetMotionState(bool moving, bool running, float speed, bool immediate = false)
        {
            if (!animator) { ActiveState = "Static"; return; }
            if (!moving)
            {
                if (hasIdle) SetState(idle, "Idle", 1f, immediate);
                // Doctor source has locomotion only. Freeze a real walk pose, not a fictional idle clip.
                else if (hasWalk) SetState(walk, "Walk (paused)", 0f, immediate || ActiveState != "Walk (paused)", .5f);
                return;
            }
            if (running && hasRun) SetState(run, "Run", Mathf.Clamp(speed / 3.2f, .65f, 1.55f), immediate);
            else if(hasWalk) SetState(walk, "Walk", Mathf.Clamp(speed / 1.45f, .65f, 1.7f), immediate);
        }
        static bool Play(AudioSource source, AudioClip[] clips, ref int index, float level)
        {
            if (!source || !HasClips(clips)) return false;
            var clip = clips[index % clips.Length]; index = (index + 1) % clips.Length;
            if (!clip) return false;
            if (!source.isPlaying) source.PlayOneShot(clip, level);
            return true; // Suppress legacy sound even while a real clip is still playing.
        }
        internal bool Step(float level) => Valid && Play(footSource, data.stepSounds, ref steps, level);
        internal bool Voice(float level) => Valid && Play(voiceSource, data.voiceSounds, ref voices, level);
        internal void Motion(bool moving, bool running, bool frozen, float speed, float distance)
        {
            if (!Valid) return;
            float now = Time.time;
            if (frozen) { if (animator) animator.speed = 0; return; }
            if(now>=attackUntil) SetMotionState(moving, running, speed);
            // Only play discrete recorded footsteps, never create emitters every frame.
            if(moving && HasFootsteps && distance<16 && now>=nextStep)
            {
                Step(sourceCode=="173"?.60f:.43f);
                nextStep=now+(sourceCode=="173"?.72f:running?.33f:.61f);
            }
            if (HasVoice && distance < 13f && now >= nextVoice)
            {
                Voice(sourceCode=="939"?.43f:.37f);
                nextVoice = now + (sourceCode=="106"?5.8f:6.4f);
            }
        }
        internal void Attack()
        {
            if(!Valid)return;
            if (hasAttack) { attackUntil = Time.time + .68f; SetState(attack, "Attack", 1f, true); }
            if(!Play(voiceSource, data.attackSounds, ref attacks, .72f)) Voice(.65f);
        }
        internal void Fall()
        {
            if(animator) animator.enabled=false;
            if(footSource) footSource.Stop();
            if(voiceSource) voiceSource.Stop();
        }
        internal void Restore()
        {
            if (animator) animator.enabled = true;
            attackUntil=0;
            SetMotionState(false,false,0,true);
        }
    }
}
