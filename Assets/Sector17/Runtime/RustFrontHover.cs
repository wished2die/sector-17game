using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sector17
{
    /// <summary>Pointer/focus feedback shared by keyboard and mouse controls.</summary>
    public sealed class RustFrontHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] RustFrontCanvas owner;
        [SerializeField] Image target;
        [SerializeField] Color baseColor;
        [SerializeField] RustFrontCanvas.ActionId action;
        bool hot, focused;
        internal void Bind(RustFrontCanvas view,Image image,RustFrontCanvas.ActionId id){owner=view;target=image;baseColor=image.color;action=id;Connect();}
        internal void Connect(){var b=GetComponent<Button>();b.onClick.RemoveListener(Click);b.onClick.AddListener(Click);}
        void Click(){owner.Activate(action);}
        public void OnPointerEnter(PointerEventData e){hot=true;owner.Feedback(true);}
        public void OnPointerExit(PointerEventData e){hot=false;}
        public void OnSelect(BaseEventData e){focused=true;}
        public void OnDeselect(BaseEventData e){focused=false;}
        void OnDisable(){hot=focused=false;if(target)target.color=baseColor;}
        void Update(){var to=hot||focused?Color.Lerp(baseColor,Color.white,.18f):baseColor;if(target.color!=to)target.color=Color.Lerp(target.color,to,1-Mathf.Exp(-16*Time.unscaledDeltaTime));}
    }
}
