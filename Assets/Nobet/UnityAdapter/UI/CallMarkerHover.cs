using UnityEngine;using UnityEngine.EventSystems;
namespace Nobet.UnityAdapter.UI {
public sealed class CallMarkerHover : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler {
 public GameObject Tooltip;
 public void OnPointerEnter(PointerEventData e){if(Tooltip!=null)Tooltip.SetActive(true);}
 public void OnPointerExit(PointerEventData e){if(Tooltip!=null)Tooltip.SetActive(false);}
 void OnDisable(){if(Tooltip!=null)Tooltip.SetActive(false);}
}}
