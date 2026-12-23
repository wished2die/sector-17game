using System;
using UnityEngine;

namespace Sector17
{
    // One visual child of the generated held item. All distances are in the item's local frame.
    [DisallowMultipleComponent]
    public sealed class WeaponViewmodel : MonoBehaviour
    {
        public const string Folder = "Sector17/Viewmodels/";
        public Transform MuzzlePoint, ShellEjection, AimPoint, LeftHandGrip, RightHandGrip;
        [Header("Optional moving groups")]
        public Transform Slide, Magazine;
        [Min(0)] public float slideTravel = .046f;
        public Vector3 magazineOffset = new Vector3(-.12f, -.31f, .04f);
        [Tooltip("Offset in camera space at the peak of the reload pose")]
        public Vector3 reloadOffset = new Vector3(-.06f, .14f, .045f);
        [Tooltip("Radius used by the procedural fingers, in arm space")]
        [Range(.01f,.05f)] public float gripRadius = .026f;
        [Range(.01f,.05f)] public float supportRadius = .030f;
        [Range(.01f,.05f)] public float magazineRadius = .015f;
        internal float SupportRadius { get; private set; }
        internal Vector3 SupportContact => new Vector3(0, -SupportRadius - .013f, .074f);

        Vector3 slideRest, magazineRest, magazineCenter;
        Quaternion magazineRotation;
        static readonly bool PreviewFlag = Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-viewmodels-preview") >= 0;
#if UNITY_EDITOR
        public static bool EditorPreview
        {
            get => UnityEditor.SessionState.GetBool("Sector17.WeaponPreview", false);
            set => UnityEditor.SessionState.SetBool("Sector17.WeaponPreview", value);
        }
        static bool Preview => EditorPreview || PreviewFlag;
#else
        static bool Preview => PreviewFlag;
#endif

        public bool Valid()
        {
            bool Own(Transform point) => point && point != transform && point.IsChildOf(transform);
            if (!gameObject.activeSelf || !Own(MuzzlePoint) || !Own(ShellEjection) || !Own(AimPoint) ||
                !Own(LeftHandGrip) || !Own(RightHandGrip) || (Slide && !Own(Slide)) || (Magazine && !Own(Magazine)))
                return false;
            if (GetComponentInChildren<Rigidbody>(true) || GetComponentInChildren<Camera>(true) ||
                GetComponentInChildren<FieldWeaponRig>(true)) return false;
            bool visible = false;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                bool active = true;
                for (var t = renderer.transform; t != transform; t = t.parent) active &= t.gameObject.activeSelf;
                if (!active) continue;
                var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                    renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (!mesh || !renderer.sharedMaterial) return false;
                visible = true;
            }
            return visible;
        }

        internal static bool TryMount(IndustrialArt art, Transform holder, int id)
        {
            if (!RangedCatalog.TryGet(id, out var item) || item.Family == RangedFamily.Bow ||
                item.Family == RangedFamily.Crossbow) return false;
            var asset = Preview ? Resources.Load<GameObject>(Folder + "Preview/" + item.Code) : null;
            if (!asset) asset = Resources.Load<GameObject>(Folder + item.Code);
            if (!asset) return false;
            if (!asset.TryGetComponent<WeaponViewmodel>(out var prefab) || !prefab.Valid())
            {
                Debug.LogWarning("Invalid FPS viewmodel, using procedural art: " + item.Code);
                return false;
            }

            var view = Instantiate(prefab, holder, false);
            view.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            view.transform.localScale = Vector3.one;
            if (view.Slide) view.slideRest = view.Slide.localPosition;
            if (view.Magazine)
            {
                view.magazineRest = view.Magazine.localPosition;
                view.magazineRotation = view.Magazine.localRotation;
                var part = view.Magazine.GetComponentInChildren<Renderer>();
                if (part) view.magazineCenter = view.Magazine.InverseTransformPoint(part.transform.TransformPoint(part.localBounds.center));
            }
            // Keep the original marker paths for effects, verification and procedural posing.
            IndustrialArt.Group(holder, RangedArt.FrontMarker, Vector3.zero);
            IndustrialArt.Group(holder, RangedArt.SupportMarker, Vector3.zero);
            IndustrialArt.Group(holder, RangedArt.SightMarker, Vector3.zero);
            var rig = holder.gameObject.AddComponent<FieldWeaponRig>();
            rig.Bind(art, item, default);
            rig.View = view;
            view.Solve(rig, 0, 0, 0);
            return true;
        }

        internal Quaternion GripRotation => RightHandGrip.parent == transform ? RightHandGrip.localRotation :
            Quaternion.Inverse(transform.rotation) * RightHandGrip.rotation;

        // A fixed palm socket owns the item. Solve back from authored grip to socket, never
        // parent the wrist to its own descendant. The mirrored arm reads the other target.
        internal void Solve(FieldWeaponRig rig, float travel, float move, float envelope)
        {
            var root = rig.transform;
            transform.localPosition = RightHandGrip.parent == transform ? -RightHandGrip.localPosition :
                -transform.InverseTransformPoint(RightHandGrip.position);
            if (Slide)
                Slide.localPosition = slideRest + Slide.parent.InverseTransformVector(root.TransformVector(Vector3.back * (travel * slideTravel)));
            if (Magazine)
            {
                Magazine.localPosition = magazineRest + Magazine.parent.InverseTransformVector(root.TransformVector(magazineOffset * move));
                Magazine.localRotation = magazineRotation * Quaternion.Euler(12 * move, 0, -13 * move);
            }
            rig.Front.SetPositionAndRotation(MuzzlePoint.position, MuzzlePoint.rotation);
            rig.Sight.SetPositionAndRotation(AimPoint.position, AimPoint.rotation);
            var grip = root.InverseTransformPoint(LeftHandGrip.position);
            var load = Magazine ? root.InverseTransformPoint(Magazine.TransformPoint(magazineCenter)) :
                grip + new Vector3(-.038f, -.09f, -.114f);
            SupportRadius = Magazine ? Mathf.Lerp(supportRadius, magazineRadius, envelope) : supportRadius;
            rig.Support.localPosition = Vector3.Lerp(grip, load, envelope);
            rig.Support.rotation = LeftHandGrip.rotation;
        }
    }
}
