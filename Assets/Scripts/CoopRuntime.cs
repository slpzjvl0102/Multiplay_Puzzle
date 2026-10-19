using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
namespace PriorityVolumes {
public partial class CoopPrototype:MonoBehaviour {
 const float Eye=1.5f,LockTolerance=.001f;
 CoopLink link=new CoopLink();CoopWorld state;List<Block> blocks=new List<Block>();List<Piece> pieces=new List<Piece>();
 Camera cam;CharacterController controller;GameObject root,edges,clues;Material[] mats;Material lineMat;
 bool host,started,clearFocus,dragging,photoPending,verification,probe,photoCapture;
 string address="127.0.0.1",portText="27841",notice="Host: 배치자 / Join: 탐색자",photoStatus="아직 공유된 사진이 없습니다",focused="";
 int port=27841,active,dragAxis,photoId,requestId,lastAck=-1;string photoHash="",lastAckHash="";int peerStructures,peerClues;
 Texture2D photo,dot;byte[] photoBytes;float photoSentAt,lastPose,lastProbe,vy,yaw=135,pitch=38,distance=34,lookYaw=45,lookPitch;
 Vector3 focus=new Vector3(10,2,4),observer,dragMouse;Vector3[] dragPositions;Vector2 dragDirection;float dragPixels;
 HashSet<int> selected=new HashSet<int>{0};string[] xyz={"0","0","0"};Stack<CoopWorld> undo=new Stack<CoopWorld>(),redo=new Stack<CoopWorld>();
 Color[] colors={new Color(.16f,.78f,.98f),new Color(1,.55f,.23f),new Color(.72f,.45f,1)};
 GUIStyle title,heading,label,small,button,input;bool styles;bool bodyBlocked;string reportDir;float lastNavigation;
 string photoCanonical="";List<string> tests=new List<string>();
 CoopMapAuthoring authoring;CoopWorld initialWorld;
 public void Initialize(CoopMapAuthoring source,CoopWorld snapshot){authoring=source;initialWorld=snapshot.Copy();}
 void Start(){Application.targetFrameRate=60;QualitySettings.vSyncCount=0;Application.runInBackground=true;
  var args=Environment.GetCommandLineArgs();verification=args.Contains("--verify-coop");probe=args.Contains("--probe")||verification;
  for(int i=0;i<args.Length-1;i++){if(args[i]=="--port")int.TryParse(args[i+1],out port);if(args[i]=="--join")address=args[i+1];}portText=port.ToString();
  reportDir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Verification"));Directory.CreateDirectory(reportDir);
  if(!authoring||initialWorld==null){Debug.LogError("Coop runtime requires a CoopMapAuthoring scene.");enabled=false;return;}
  authoring.blocksRoot.gameObject.SetActive(false);
  cam=authoring.roleCamera;
  colors=initialWorld.definitions.Select(d=>d.color).ToArray();
  lookYaw=initialWorld.yaw;lookPitch=initialWorld.pitch;
  mats=colors.Select(c=>{var m=new Material(Resources.Load<Material>("Solid"));m.color=c;m.SetFloat("_Glossiness",.1f);return m;}).ToArray();lineMat=new Material(Resources.Load<Material>("Line"));
  controller=new GameObject("Explorer body").AddComponent<CharacterController>();controller.transform.SetParent(transform);controller.height=1.7f;controller.radius=.27f;controller.center=Vector3.up*.85f;controller.stepOffset=.3f;controller.skinWidth=.025f;
  ResetWorld(false);if(args.Contains("--host"))StartHost();else if(args.Contains("--join"))StartJoin();
 }
 void StartHost(){host=true;started=true;try{port=int.Parse(portText);link.Host(port);notice="배치자 Host 대기 · 탐색자가 Join하면 시작합니다";}catch(Exception e){started=false;notice=e.Message;}Rebuild(false);if(verification)StartCoroutine(VerifyHost());}
 void StartJoin(){host=false;started=true;try{port=int.Parse(portText);link.Join(address,port);notice="탐색자 연결 중";}catch(Exception e){notice=e.Message;}ReleaseMouse();Rebuild(false);}
 void ResetWorld(bool publish=true){EndPlacementGesture();int revision=state==null?1:state.revision+1;state=initialWorld.Copy();state.revision=revision;observer=state.observer;lookYaw=state.yaw;lookPitch=state.pitch;Teleport(state.body);undo.Clear();redo.Clear();selected=new HashSet<int>{0};active=0;Rebuild(false);SyncFields();if(publish)Publish();}
 void Teleport(Vector3 p){controller.enabled=false;controller.transform.position=p;controller.enabled=true;vy=0;}
 Vector3 BodyEye=>state.body+Vector3.up*Eye;
 bool CanEdit=>host&&link.Connected&&state.control;
 bool IsLocked(int id)=>state.locked.Contains(id);
 bool BodyPenetrates()=>Physics.CheckCapsule(state.body+Vector3.up*.29f,state.body+Vector3.up*1.41f,.26f,1<<8);
 bool Supported()=>Physics.Raycast(state.body+Vector3.up*.08f,Vector3.down,.35f,1<<8);
 void Rebuild(bool checkObserver=true){blocks=state.positions.Select((p,i)=>state.definitions[i].CreateBlock(i,p)).ToList();pieces=Geometry.Build(blocks,state.order.ToList());
  if(root){root.SetActive(false);Destroy(root);}root=new GameObject("Authoritative clipped solids");root.transform.SetParent(transform);
  foreach(var p in pieces){var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=$"Owner {p.owner} / {(p.shell?"shell":"interior")}";o.layer=8;o.transform.SetParent(root.transform);o.transform.position=p.box.Center;o.transform.localScale=p.box.Size;var renderer=o.GetComponent<Renderer>();renderer.sharedMaterial=mats[p.owner];if(p.authored){var properties=new MaterialPropertyBlock();properties.SetColor("_Color",p.color);renderer.SetPropertyBlock(properties);}renderer.enabled=!host||p.shell;o.AddComponent<CoopPieceOwner>().id=p.owner;}
  Physics.SyncTransforms();bodyBlocked=BodyPenetrates();DrawEdges();BuildClues();
  if(host&&state.control&&checkObserver&&!InteriorNavigation.Connected(BodyEye,state.observer,blocks,pieces)){state.observer=BodyEye;notice="연결된 내부 통로가 끊겨 관찰 시점을 몸으로 복귀시켰습니다";}
 }
 void DrawEdges(){if(edges){edges.SetActive(false);Destroy(edges);}edges=new GameObject("External edges");edges.transform.SetParent(transform);if(!host){edges.SetActive(false);return;}
  foreach(var b in blocks){Color c=IsLocked(b.id)?new Color(1,.04f,.04f):(selected.Contains(b.id)?Color.white:colors[b.id]);var box=b.Bounds;
   for(int a=0;a<3;a++)for(int j=0;j<2;j++)for(int k=0;k<2;k++){Vector3 p=box.min;p[(a+1)%3]=j==0?box.min[(a+1)%3]:box.max[(a+1)%3];p[(a+2)%3]=k==0?box.min[(a+2)%3]:box.max[(a+2)%3];Vector3 q=p;q[a]=box.max[a];Line(p,q,c,IsLocked(b.id)?.075f:.035f);}}

 }
 void Line(Vector3 p,Vector3 q,Color c,float w){var o=new GameObject("Edge");o.transform.SetParent(edges.transform);var l=o.AddComponent<LineRenderer>();l.sharedMaterial=lineMat;l.positionCount=2;l.SetPositions(new[]{p,q});l.startWidth=l.endWidth=w;l.startColor=l.endColor=c;}
 void BuildClues(){if(clues){clues.SetActive(false);Destroy(clues);}clues=new GameObject("Explorer-only clues");clues.transform.SetParent(transform);if(host){clues.SetActive(false);return;}
  for(int i=0;i<state.definitions.Length;i++)foreach(var g in state.definitions[i].gimmicks){
   var p=state.positions[i]+g.position;if(Geometry.Owner(p,blocks,state.order.ToList())!=i)continue;
   AddClue(p,i,state.signal?Color.green:g.kind==GimmickKind.Signal?Color.yellow:new Color(.9f,.2f,.6f),g.name);
   clues.transform.GetChild(clues.transform.childCount-1).localScale=g.scale;
  }
 }
 void Interact(){
  foreach(var kind in new[]{GimmickKind.Signal,GimmickKind.Exit})
   for(int i=0;i<state.definitions.Length;i++)foreach(var g in state.definitions[i].gimmicks){
    var p=state.positions[i]+g.position;
    if(g.kind!=kind||Vector3.Distance(state.body,p)>=g.radius||Geometry.Owner(p,blocks,state.order.ToList())!=i)continue;
    if(kind==GimmickKind.Signal)state.signal=true;else if(state.signal)state.won=true;
   }
  state.revision++;BuildClues();Publish();
 }
 void AddClue(Vector3 p,int owner,Color color,string text){if(Geometry.Owner(p,blocks,state.order.ToList())!=owner)return;var o=GameObject.CreatePrimitive(PrimitiveType.Sphere);o.name=text;o.transform.SetParent(clues.transform);o.transform.position=p;o.transform.localScale=Vector3.one*.55f;Destroy(o.GetComponent<Collider>());var renderer=o.GetComponent<Renderer>();renderer.sharedMaterial=mats[owner];var properties=new MaterialPropertyBlock();properties.SetColor("_Color",color);renderer.SetPropertyBlock(properties);}
 void Save(){lastWheel=-100;undo.Push(state.Copy());redo.Clear();}
 void Restore(CoopWorld old){EndPlacementGesture();state.positions=old.positions;state.order=old.order;state.revision++;Rebuild();Publish();SyncFields();}
 void Undo(){if(!CanEdit||undo.Count==0)return;redo.Push(state.Copy());Restore(undo.Pop());notice="배치 Undo · 몸과 잠금 집합은 고정";}
 void Redo(){if(!CanEdit||redo.Count==0)return;undo.Push(state.Copy());Restore(redo.Pop());}
 bool MoveGroup(Vector3 delta,bool save=true){if(!CanEdit||selected.Count==0)return false;if(selected.Any(IsLocked)){notice="선택 묶음에 잠긴 블록이 포함되어 이동을 막았습니다";return false;}if(delta.sqrMagnitude<1e-10f)return true;if(save)Save();foreach(int id in selected)state.positions[id]+=delta;state.revision++;Rebuild();Publish();SyncFields();return true;}
 void SetOrder(int[] order){if(!CanEdit)return;Save();state.order=order;state.revision++;Rebuild();Publish();notice=bodyBlocked?"몸 관통! 배치를 수정하거나 Undo하세요. OFF 불가":"Priority 적용 · 몸의 world 위치 유지";}
 void ToggleControl(){EndPlacementGesture();if(!host||!link.Connected){notice="탐색자 연결이 필요합니다";return;}
  if(!state.control){state.control=true;state.session++;var locked=new List<int>();Vector3 eye=BodyEye;
   foreach(var b in blocks)if(eye.x>=b.Bounds.min.x-LockTolerance&&eye.x<=b.Bounds.max.x+LockTolerance&&eye.y>=b.Bounds.min.y-LockTolerance&&eye.y<=b.Bounds.max.y+LockTolerance&&eye.z>=b.Bounds.min.z-LockTolerance&&eye.z<=b.Bounds.max.z+LockTolerance)locked.Add(b.id);
   if(locked.Count==0&&state.lastSupport>=0&&state.lastSupport<blocks.Count)locked.Add(state.lastSupport);
   state.locked=locked.ToArray();state.observer=eye;undo.Clear();redo.Clear();notice="컨트롤 ON · 몸 고정 / 탐색자 관찰 비행 / 빨강 모서리 이동 잠금";
  }else{bodyBlocked=BodyPenetrates();if(bodyBlocked){notice="몸이 벽/기둥에 관통했습니다. 컨트롤 OFF를 거부합니다. 배치 수정 또는 Undo하세요";return;}state.control=false;state.locked=new int[0];state.observer=BodyEye;notice=Supported()?"컨트롤 OFF · 몸으로 보행 재개":"컨트롤 OFF · 바닥 없음: 탐색자가 중력으로 낙하합니다";}
  state.revision++;DrawEdges();Publish();
 }
 void Publish(){if(link.Connected)link.Send(new CoopWire{type="world",world=state});}
 string GeometryHash(){using(var sha=SHA256.Create()){string s=string.Join(";",pieces.Select(p=>$"{p.owner},{p.face},{p.box.min.ToString("F4")},{p.box.max.ToString("F4")}"));return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s))).Replace("-","");}}
 void Receive(){link.PollAccept();while(link.received.TryDequeue(out var json)){CoopWire m;try{m=JsonUtility.FromJson<CoopWire>(json);}catch{continue;}if(m==null)continue;
   if(m.type=="connected"){notice="두 역할 연결됨";if(host){Publish();if(photoBytes!=null)link.Send(new CoopWire{type="photo",image=photoCanonical,hash=photoHash,photoId=photoId});else link.Send(new CoopWire{type="photoClear"});}else link.Send(new CoopWire{type="hello"});continue;}
   if(m.type=="disconnected"){ReleaseMouse();photoPending=false;photoStatus="연결 끊김 · 마지막 사진 유지";notice="연결 끊김 · 몸/배치 상태 보존. Join 재접속 가능";continue;}
   if(host){
    if(m.type=="hello"){Publish();if(photoBytes!=null)link.Send(new CoopWire{type="photo",image=photoCanonical,hash=photoHash,photoId=photoId});else link.Send(new CoopWire{type="photoClear"});}
    if(m.type=="ack"){lastAck=m.revision;lastAckHash=m.hash;peerStructures=m.visibleStructures;peerClues=m.visibleClues;}
    if(m.type=="pose"&&m.revision==state.revision){if(state.control){if(InteriorNavigation.Clear(m.observer,blocks,pieces))state.observer=m.observer;}else{state.body=m.body;state.observer=state.body+Vector3.up*Eye;state.yaw=m.yaw;state.pitch=m.pitch;
      if(Physics.Raycast(state.body+Vector3.up*.1f,Vector3.down,out var hit,.5f,1<<8)){var o=hit.collider.GetComponent<CoopPieceOwner>();if(o)state.lastSupport=o.id;}bodyBlocked=BodyPenetrates();}}
    if(m.type=="photoRequest"){if(string.IsNullOrEmpty(m.image)||m.image.Length>3*1024*1024)continue;try{var bytes=Convert.FromBase64String(m.image);SetPhoto(bytes,++photoId);photoCanonical=m.image;link.Send(new CoopWire{type="photo",image=photoCanonical,hash=photoHash,photoId=photoId,request=m.request});}catch(Exception e){notice="사진 수신 실패: "+e.Message;}}
    if(m.type=="interact"&&!state.control)Interact();
    if(m.type=="testResult"&&verification)tests.Add(m.text);
   }else{
    if(m.type=="world"&&m.world!=null){if(!ValidSnapshot(m.world)){notice="Host map data is incompatible or invalid";continue;}state=m.world;UpdatePalette();Teleport(state.body);observer=state.observer;lookYaw=state.yaw;lookPitch=state.pitch;Rebuild(false);link.Send(new CoopWire{type="ack",revision=state.revision,hash=GeometryHash(),visibleStructures=pieces.Count(p=>!p.shell),visibleClues=clues.transform.childCount});}
    if(m.type=="photoClear"){if(photo)Destroy(photo);photo=null;photoBytes=null;photoHash="";photoId=0;photoPending=false;photoStatus="아직 공유된 사진이 없습니다";}
    if(m.type=="photo"){try{SetPhoto(Convert.FromBase64String(m.image),m.photoId);photoPending=false;}catch{photoPending=false;photoStatus="사진 처리 실패 · 이전 사진 유지";}}
    if(m.type=="test"&&verification)StartCoroutine(ClientTest(m.text));
   }
  }}
 void CaptureMouse(){clearFocus=true;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
 void ReleaseMouse(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
 void OnApplicationFocus(bool focused){if(!focused){ReleaseMouse();EndPlacementGesture();}}
 void OnApplicationQuit(){link.Dispose();}
 void OnDestroy(){link.Dispose();ReleaseMouse();if(authoring&&authoring.blocksRoot)authoring.blocksRoot.gameObject.SetActive(true);if(mats!=null)foreach(var m in mats)if(m)Destroy(m);if(lineMat)Destroy(lineMat);if(photo)Destroy(photo);if(dot)Destroy(dot);}
 void UpdatePalette(){
  var next=state.definitions.Select(d=>d.color).ToArray();
  if(mats!=null&&colors.SequenceEqual(next))return;
  if(mats!=null)foreach(var m in mats)Destroy(m);
  colors=next;
  mats=colors.Select(c=>{var m=new Material(Resources.Load<Material>("Solid"));m.color=c;return m;}).ToArray();
 }
 static bool ValidSnapshot(CoopWorld w){
  int n=w.definitions==null?0:w.definitions.Length;
  return n>0&&n<=128&&w.positions!=null&&w.positions.Length==n&&w.order!=null&&w.order.Length==n&&w.order.Distinct().Count()==n&&w.order.All(i=>i>=0&&i<n)&&w.locked!=null&&w.locked.All(i=>i>=0&&i<n)&&w.definitions.All(d=>d!=null&&d.solids!=null&&d.gimmicks!=null);
 }
 void SetPhoto(byte[] bytes,int id){var t=new Texture2D(2,2);if(!t.LoadImage(bytes)){Destroy(t);throw new IOException("Invalid PNG");}if(photo)Destroy(photo);photo=t;photoBytes=bytes;photoId=id;using(var sha=SHA256.Create())photoHash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");photoStatus="최신 공유 사진 #"+id;
  if(probe)File.WriteAllBytes(Path.Combine(reportDir,(host?"host":"explorer")+"-latest-photo.png"),bytes);
 }
 IEnumerator TakePhoto(){if(host||photoCapture||photoPending)yield break;if(!link.Connected){photoStatus="전송 실패: 연결 없음 · 이전 사진 유지";yield break;}photoCapture=true;photoStatus="촬영 중";yield return new WaitForEndOfFrame();
  var target=new RenderTexture(960,540,24);var prevTarget=cam.targetTexture;var prevActive=RenderTexture.active;Texture2D shot=null;
  try{cam.targetTexture=target;cam.Render();RenderTexture.active=target;shot=new Texture2D(960,540,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,960,540),0,0);shot.Apply();byte[] bytes=shot.EncodeToPNG();photoPending=true;photoSentAt=Time.unscaledTime;photoStatus="사진 전송 중";link.Send(new CoopWire{type="photoRequest",request=++requestId,image=Convert.ToBase64String(bytes)});}
  finally{cam.targetTexture=prevTarget;RenderTexture.active=prevActive;if(shot)Destroy(shot);target.Release();Destroy(target);photoCapture=false;}
 }
 bool PhotoArea(Vector2 p){float w=Screen.width*.2f;return new Rect(Screen.width-w-36,24,w+12,w*9/16+45).Contains(p);}
 bool OverUI(){Vector2 p=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y);if(!started)return true;float sx=Screen.width/1920f,sy=Screen.height/1080f;if(PhotoArea(p))return true;if(p.y<90*sy||p.y>995*sy)return true;return host?(p.x<330*sx||p.x>1570*sx):(p.x<400*sx&&p.y<285*sy);}
 void Update(){Receive();if(!started)return;
  if(Input.GetKeyDown(KeyCode.Escape))ReleaseMouse();if(probe&&Input.GetKeyDown(KeyCode.F8))ScreenCapture.CaptureScreenshot(Path.Combine(reportDir,(host?"host":"explorer")+"-screen.png"));
  if(!host){if(Input.GetMouseButtonDown(0)&&!OverUI()&&link.Connected)CaptureMouse();
   if(link.Connected&&Cursor.lockState==CursorLockMode.Locked&&Application.isFocused){lookYaw+=Input.GetAxis("Mouse X")*2;lookPitch=Mathf.Clamp(lookPitch-Input.GetAxis("Mouse Y")*2,-85,85);
    if(state.control){Vector3 move=Quaternion.Euler(lookPitch,lookYaw,0)*new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical"));if(Input.GetKey(KeyCode.E))move+=Vector3.up;if(Input.GetKey(KeyCode.Q))move-=Vector3.up;observer=InteriorNavigation.Fly(observer,Vector3.ClampMagnitude(move,1)*3*Time.deltaTime,blocks,pieces);}
    else {Vector3 move=Quaternion.Euler(0,lookYaw,0)*new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical"));move=Vector3.ClampMagnitude(move,1)*(Input.GetKey(KeyCode.LeftShift)?5:3);if(controller.isGrounded&&vy<0)vy=-2;if(controller.isGrounded&&Input.GetKeyDown(KeyCode.Space))vy=5;vy-=16*Time.deltaTime;controller.Move((move+Vector3.up*vy)*Time.deltaTime);state.body=controller.transform.position;observer=state.body+Vector3.up*Eye;
     if(Input.GetKeyDown(KeyCode.E))link.Send(new CoopWire{type="interact"});}
   }
   if(link.Connected&&!state.control&&!(Cursor.lockState==CursorLockMode.Locked&&Application.isFocused)){if(controller.isGrounded&&vy<0)vy=-2;vy-=16*Time.deltaTime;controller.Move(Vector3.up*vy*Time.deltaTime);state.body=controller.transform.position;observer=state.body+Vector3.up*Eye;}
   cam.transform.SetPositionAndRotation(state.control?observer:controller.transform.position+Vector3.up*Eye,Quaternion.Euler(lookPitch,lookYaw,0));
   if(Input.GetKeyDown(KeyCode.F))StartCoroutine(TakePhoto());
   if(link.Connected&&Time.unscaledTime-lastPose>.05f){lastPose=Time.unscaledTime;link.Send(new CoopWire{type="pose",revision=state.revision,body=controller.transform.position,observer=observer,yaw=lookYaw,pitch=lookPitch});}
  }else{
   UpdatePlacementInput();
  }
  if(photoPending&&Time.unscaledTime-photoSentAt>8){photoPending=false;photoStatus="전송 확인 실패 · 다시 촬영 가능 / 기존 사진 유지";}
 }
 void Select(int id,bool multi){EndPlacementGesture();if(!multi)selected.Clear();if(multi&&selected.Contains(id)&&selected.Count>1)selected.Remove(id);else selected.Add(id);active=selected.Contains(id)?id:selected.First();SyncFields();DrawEdges();}
 void SyncFields(){for(int i=0;i<3;i++)xyz[i]=state.positions[active][i].ToString("F3",System.Globalization.CultureInfo.InvariantCulture);}
 [Serializable]class Probe {public bool host,connected,control,blocked,supported,signal,won,lockedCursor;public int revision,session,photoId,lastAck,structures,clueCount,active;public int[] locks,order,selection;public float cameraDistance;public int undoCount,redoCount;public Vector3[] blockScreen;public Vector3 body,observer;public Vector3[] positions;public string hash,geometry,notice,photoStatus,field;}
 void LateUpdate(){if(!probe||Time.unscaledTime-lastProbe<.15f)return;lastProbe=Time.unscaledTime;var p=new Probe{host=host,connected=link.Connected,control=state.control,blocked=BodyPenetrates(),supported=Supported(),signal=state.signal,won=state.won,lockedCursor=Cursor.lockState==CursorLockMode.Locked,revision=state.revision,session=state.session,photoId=photoId,lastAck=lastAck,structures=host?0:pieces.Count(x=>!x.shell),clueCount=clues?clues.transform.childCount:0,active=active,locks=state.locked,order=state.order,body=state.body,observer=host?state.observer:observer,positions=state.positions,hash=photoHash,geometry=GeometryHash(),notice=notice,photoStatus=photoStatus,field=focused,selection=selected.OrderBy(i=>i).ToArray(),cameraDistance=distance,undoCount=undo.Count,redoCount=redo.Count,blockScreen=blocks.Select(b=>cam.WorldToScreenPoint(b.Bounds.Center)).ToArray()};File.WriteAllText(Path.Combine(reportDir,(host?"host":"explorer")+"-state.json"),JsonUtility.ToJson(p));}
}
public class CoopPieceOwner:MonoBehaviour{public int id;}
}
