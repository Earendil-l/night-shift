using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace Nobet.UnityAdapter.UI {
// Subdivides the UI quad so alpha can fade at every edge without changing the source art.
public sealed class FeatherPortrait : BaseMeshEffect {
 public override void ModifyMesh(VertexHelper vh) {
 if(!IsActive()||vh.currentVertCount<4)return;
 var v=new UIVertex[4];for(int i=0;i<4;i++)vh.PopulateUIVertex(ref v[i],i);
 vh.Clear(); const int n=20;
 for(int y=0;y<=n;y++)for(int x=0;x<=n;x++){
 float u=x/(float)n,w=y/(float)n;var a=UIVertex.simpleVert;
 a.position=Vector3.Lerp(Vector3.Lerp(v[0].position,v[3].position,u),Vector3.Lerp(v[1].position,v[2].position,u),w);
 a.uv0=Vector4.Lerp(Vector4.Lerp(v[0].uv0,v[3].uv0,u),Vector4.Lerp(v[1].uv0,v[2].uv0,u),w);
 var c=(Color)v[0].color;float edge=Mathf.Min(u,1-u,w,1-w);c.a*=Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/.10f));a.color=c;vh.AddVert(a);
 }
 for(int y=0;y<n;y++)for(int x=0;x<n;x++){int k=y*(n+1)+x;vh.AddTriangle(k,k+n+1,k+1);vh.AddTriangle(k+1,k+n+1,k+n+2);}
 }
}
public sealed class DeckCardMotion : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler {
 RectTransform rt; Vector2 home;float angle;int order;bool hover;
 public void Init(Vector2 position,float rotation,int index){rt=(RectTransform)transform;home=position;angle=rotation;order=index;rt.anchoredPosition=home;rt.localRotation=Quaternion.Euler(0,0,angle);}
 public void OnPointerEnter(PointerEventData e){hover=true;transform.SetAsLastSibling();}
 public void OnPointerExit(PointerEventData e){hover=false;transform.SetSiblingIndex(Mathf.Min(order,transform.parent.childCount-1));}
 void Update(){if(rt==null)return;float t=1-Mathf.Exp(-14*Time.unscaledDeltaTime);rt.anchoredPosition=Vector2.Lerp(rt.anchoredPosition,home+(hover?new Vector2(0,24):Vector2.zero),t);rt.localScale=Vector3.Lerp(rt.localScale,Vector3.one*(hover?1.07f:1),t);rt.localRotation=Quaternion.Slerp(rt.localRotation,Quaternion.Euler(0,0,hover?0:angle),t);}
}
public sealed class DossierReveal : MonoBehaviour {
 RectTransform rt;CanvasGroup group;float time;Vector3 portraitHome;bool captured;
 void OnEnable(){rt=(RectTransform)transform;group=GetComponent<CanvasGroup>();if(group==null)group=gameObject.AddComponent<CanvasGroup>();time=0;captured=false;group.alpha=0;}
 void Update(){if(time >= .7f)return;if(group==null){group=GetComponent<CanvasGroup>();if(group==null)group=gameObject.AddComponent<CanvasGroup>();}time+=Time.unscaledDeltaTime;float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(time/.45f));group.alpha=t;rt.localScale=new Vector3(Mathf.Lerp(.76f,1,t),1,1);rt.anchoredPosition=new Vector2(Mathf.Lerp(150,0,t),0);
 var body=transform.Find("Body");
 if(body!=null){
  var portrait=body.Find("Portrait") as RectTransform;
  var info=body.Find("Info");
  float slide=Mathf.SmoothStep(0,1,Mathf.Clamp01((time-.18f)/.38f));
  if(portrait!=null && time < .7f){if(!captured){LayoutRebuilder.ForceRebuildLayoutImmediate(rt);portraitHome=portrait.localPosition;captured=true;}portrait.localPosition=portraitHome+new Vector3((1-slide)*240f,0,0);}
  if(info!=null){var cg=info.GetComponent<CanvasGroup>();if(cg==null)cg=info.gameObject.AddComponent<CanvasGroup>();cg.alpha=slide;cg.interactable=slide>.95f;cg.blocksRaycasts=slide>.95f;}
  if(time >= .7f && enabled){LayoutRebuilder.MarkLayoutForRebuild(rt);}
  
 }}
}
}
