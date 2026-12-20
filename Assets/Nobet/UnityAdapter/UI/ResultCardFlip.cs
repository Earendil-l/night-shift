using UnityEngine;
using UnityEngine.EventSystems;
namespace Nobet.UnityAdapter.UI {
public sealed class ResultCardFlip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
 public CanvasGroup Front,Back; public RectTransform Surface; bool over;float turn;
 public void OnPointerEnter(PointerEventData e){over=true;}
 public void OnPointerExit(PointerEventData e){over=false;}
 void Update(){turn=Mathf.MoveTowards(turn,over?1:0,Time.unscaledDeltaTime*5);Surface.localScale=new Vector3(Mathf.Max(.035f,Mathf.Abs(Mathf.Cos(turn*Mathf.PI))),1,1);bool back=turn>=.5f;Front.alpha=back?0:1;Front.blocksRaycasts=!back;Back.alpha=back?1:0;Back.blocksRaycasts=back;Back.interactable=back;}
}}
