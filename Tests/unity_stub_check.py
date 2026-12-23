#!/usr/bin/env python3
"""Prüft den Unity-Code ohne Unity: kompiliert alle Skripte gegen automatisch erzeugte, leere Platzhaltertypen (UnityEngine,
TMPro, UI Toolkit …) und meldet nur Fehler, die keinen Unity-Typ betreffen — z. B. .Add an einem Array, falsche Typen,
Namenskonflikte. Unity-API-Fehler (falsche Methode einer Unity-Klasse) findet es nicht. Aufruf: python3 Tests/unity_stub_check.py
"""
import subprocess, re, sys, os, json, tempfile
ROOT=os.path.dirname(os.path.abspath(__file__))
OUT=os.path.join(tempfile.mkdtemp(), '')
os.chdir(os.path.join(ROOT, '..', 'Assets', 'NotfallSIM', 'Scripts'))
files=subprocess.check_output('find . -name "*.cs"',shell=True,text=True).split()
structs={'Vector2','Vector3','Vector4','Quaternion','Color','Color32','Bounds','Ray','RaycastHit','BoneWeight','Matrix4x4','JointDrive','SoftJointLimit','SoftJointLimitSpring','EntityId','PhysicsScene','RaycastResult','Rect','LayerMask','Keyframe','GradientColorKey','GradientAlphaKey','Vector2Int','Vector3Int','RenderTargetIdentifier'}
enums={'KeyCode','PrimitiveType','SimulationMode','RigidbodyInterpolation','ForceMode','CollisionDetectionMode','ConfigurableJointMotion','RotationDriveMode','JointProjectionMode','RuntimeInitializeLoadType','RigidbodyConstraints','ShadowCastingMode','TextAnchor','FontStyles','TextAlignmentOptions','HideFlags','LightType','LightShadows','CameraClearFlags','FilterMode','TextureWrapMode','TextureFormat','MeshTopology','IndexFormat','ParticleSystemSimulationSpace','ParticleSystemRenderMode','AnisotropicFiltering','ShadowResolution','ShadowQuality','MsaaQuality','AntialiasingMode','AntialiasingQuality','TextOverflowModes','CursorLockMode','RenderMode','ForceMode2D','ScaleMode','LoadSceneMode','QueryTriggerInteraction','FullScreenMode','DepthTextureMode','BlendMode','CompareFunction','ColorSpace','AudioRolloffMode','ParticleSystemStopBehavior','ParticleSystemScalingMode','ParticleSystemShapeType','ParticleSystemCollisionType','ParticleSystemCollisionMode','LineAlignment','LineTextureMode','TextWrappingModes','HorizontalWrapMode','VerticalWrapMode','ContentSizeFitter.FitMode','SpriteMeshType','Space','RenderTextureFormat','ShadowmaskMode','LightRenderMode'}
generic={'NativeArray':1,'UnityAction':0,'UnityEvent':0}
ns_of={}
types=set()
types|={'Joint','Graphic','Selectable','Coroutine','Texture','ScriptableObject','VisualElement'}
statics=set()
extra=set()
def write():
    nss={'UnityEngine':[], 'TMPro':[], 'Unity.Collections':[], 'UnityEngine.EventSystems':[], 'UnityEngine.Events':[], 'UnityEngine.Rendering':[], 'UnityEngine.Rendering.Universal':[], 'UnityEngine.SceneManagement':[], 'UnityEngine.UI':[], 'UnityEngine.UIElements':[]}
    place={'TMP_Text':'TMPro','TextMeshProUGUI':'TMPro','TMP_InputField':'TMPro','TMP_FontAsset':'TMPro','TextAlignmentOptions':'TMPro','FontStyles':'TMPro','TextOverflowModes':'TMPro','TextWrappingModes':'TMPro','TMP_Dropdown':'TMPro',
           'NativeArray':'Unity.Collections','Allocator':'Unity.Collections',
           'IPointerClickHandler':'UnityEngine.EventSystems','PointerEventData':'UnityEngine.EventSystems','RaycastResult':'UnityEngine.EventSystems','EventSystem':'UnityEngine.EventSystems','IPointerEnterHandler':'UnityEngine.EventSystems','IPointerExitHandler':'UnityEngine.EventSystems','IPointerDownHandler':'UnityEngine.EventSystems','IPointerUpHandler':'UnityEngine.EventSystems','IDragHandler':'UnityEngine.EventSystems','IScrollHandler':'UnityEngine.EventSystems','StandaloneInputModule':'UnityEngine.EventSystems','BaseEventData':'UnityEngine.EventSystems','IBeginDragHandler':'UnityEngine.EventSystems','IEndDragHandler':'UnityEngine.EventSystems','EventTrigger':'UnityEngine.EventSystems',
           'UnityAction':'UnityEngine.Events','UnityEvent':'UnityEngine.Events',
           'RenderPipelineAsset':'UnityEngine.Rendering','GraphicsSettings':'UnityEngine.Rendering','ShadowCastingMode':'UnityEngine.Rendering','IndexFormat':'UnityEngine.Rendering','Volume':'UnityEngine.Rendering','VolumeProfile':'UnityEngine.Rendering','BlendMode':'UnityEngine.Rendering','CompareFunction':'UnityEngine.Rendering','ReflectionProbeMode':'UnityEngine.Rendering','AmbientMode':'UnityEngine.Rendering','DefaultReflectionMode':'UnityEngine.Rendering','VertexAttributeDescriptor':'UnityEngine.Rendering','VertexAttribute':'UnityEngine.Rendering','VertexAttributeFormat':'UnityEngine.Rendering','MeshUpdateFlags':'UnityEngine.Rendering','SubMeshDescriptor':'UnityEngine.Rendering','ReflectionProbeRefreshMode':'UnityEngine.Rendering','ReflectionProbeTimeSlicingMode':'UnityEngine.Rendering','ClampedFloatParameter':'UnityEngine.Rendering','VolumeComponent':'UnityEngine.Rendering','ShadowSamplingMode':'UnityEngine.Rendering',
           'UniversalRenderPipelineAsset':'UnityEngine.Rendering.Universal','UniversalAdditionalCameraData':'UnityEngine.Rendering.Universal','MsaaQuality':'UnityEngine.Rendering.Universal','AntialiasingMode':'UnityEngine.Rendering.Universal','AntialiasingQuality':'UnityEngine.Rendering.Universal','ShadowResolution':'UnityEngine.Rendering.Universal','Bloom':'UnityEngine.Rendering.Universal','Tonemapping':'UnityEngine.Rendering.Universal','TonemappingMode':'UnityEngine.Rendering.Universal','ColorAdjustments':'UnityEngine.Rendering.Universal','Vignette':'UnityEngine.Rendering.Universal','UniversalAdditionalLightData':'UnityEngine.Rendering.Universal',
           'SceneManager':'UnityEngine.SceneManagement','Scene':'UnityEngine.SceneManagement','LoadSceneMode':'UnityEngine.SceneManagement',
           'Button':'UnityEngine.UI','Image':'UnityEngine.UI','RawImage':'UnityEngine.UI','LayoutElement':'UnityEngine.UI','ScrollRect':'UnityEngine.UI','VerticalLayoutGroup':'UnityEngine.UI','HorizontalLayoutGroup':'UnityEngine.UI','ContentSizeFitter':'UnityEngine.UI','Slider':'UnityEngine.UI','Toggle':'UnityEngine.UI','Text':'UnityEngine.UI','GridLayoutGroup':'UnityEngine.UI','Mask':'UnityEngine.UI','RectMask2D':'UnityEngine.UI','Graphic':'UnityEngine.UI','CanvasScaler':'UnityEngine.UI','GraphicRaycaster':'UnityEngine.UI','Scrollbar':'UnityEngine.UI','Selectable':'UnityEngine.UI','ColorBlock':'UnityEngine.UI','Navigation':'UnityEngine.UI','LayoutRebuilder':'UnityEngine.UI','Outline':'UnityEngine.UI','Shadow':'UnityEngine.UI','InputField':'UnityEngine.UI','Dropdown':'UnityEngine.UI',
           'VisualElement':'UnityEngine.UIElements','Label':'UnityEngine.UIElements','UIDocument':'UnityEngine.UIElements','ScrollView':'UnityEngine.UIElements','PanelSettings':'UnityEngine.UIElements','StyleLength':'UnityEngine.UIElements','Length':'UnityEngine.UIElements','LengthUnit':'UnityEngine.UIElements','DisplayStyle':'UnityEngine.UIElements','ClickEvent':'UnityEngine.UIElements','Position':'UnityEngine.UIElements','FlexDirection':'UnityEngine.UIElements','Align':'UnityEngine.UIElements','Justify':'UnityEngine.UIElements','StyleColor':'UnityEngine.UIElements','PickingMode':'UnityEngine.UIElements','Wrap':'UnityEngine.UIElements','Overflow':'UnityEngine.UIElements','StyleFloat':'UnityEngine.UIElements','TextField':'UnityEngine.UIElements','Toggle_':'UnityEngine.UIElements','WhiteSpace':'UnityEngine.UIElements','Visibility':'UnityEngine.UIElements','StyleSheet':'UnityEngine.UIElements','Cursor_':'UnityEngine.UIElements','StyleEnum':'UnityEngine.UIElements','TextOverflow':'UnityEngine.UIElements','StyleKeyword':'UnityEngine.UIElements','PointerDownEvent':'UnityEngine.UIElements','PointerUpEvent':'UnityEngine.UIElements','PointerMoveEvent':'UnityEngine.UIElements','WheelEvent':'UnityEngine.UIElements','GeometryChangedEvent':'UnityEngine.UIElements','Background':'UnityEngine.UIElements','FontDefinition':'UnityEngine.UIElements','EventCallback':'UnityEngine.UIElements','TrickleDown':'UnityEngine.UIElements','Scroller':'UnityEngine.UIElements','ScrollViewMode':'UnityEngine.UIElements','ScrollerVisibility':'UnityEngine.UIElements','TextElement':'UnityEngine.UIElements','Slider_':'UnityEngine.UIElements','BackgroundSize':'UnityEngine.UIElements','BackgroundSizeType':'UnityEngine.UIElements','StyleBackgroundSize':'UnityEngine.UIElements','Image_':'UnityEngine.UIElements','Button_':'UnityEngine.UIElements','Foldout':'UnityEngine.UIElements','KeyDownEvent':'UnityEngine.UIElements','MouseDownEvent':'UnityEngine.UIElements','PointerLeaveEvent':'UnityEngine.UIElements','PointerEnterEvent':'UnityEngine.UIElements','ChangeEvent':'UnityEngine.UIElements','IStyle':'UnityEngine.UIElements','IResolvedStyle':'UnityEngine.UIElements','StyleBackground':'UnityEngine.UIElements','StyleInt':'UnityEngine.UIElements','TextAnchor_':'UnityEngine.UIElements','Translate':'UnityEngine.UIElements','StyleTranslate':'UnityEngine.UIElements','Angle':'UnityEngine.UIElements','Rotate':'UnityEngine.UIElements','StyleRotate':'UnityEngine.UIElements','Scale':'UnityEngine.UIElements','StyleScale':'UnityEngine.UIElements','TransformOrigin':'UnityEngine.UIElements','StyleTransformOrigin':'UnityEngine.UIElements','EasingMode':'UnityEngine.UIElements','TimeValue':'UnityEngine.UIElements','StylePropertyName':'UnityEngine.UIElements','EasingFunction':'UnityEngine.UIElements','MeshGenerationContext':'UnityEngine.UIElements','Painter2D':'UnityEngine.UIElements','LineCap':'UnityEngine.UIElements','LineJoin':'UnityEngine.UIElements','ArcDirection':'UnityEngine.UIElements','Vertex':'UnityEngine.UIElements','MeshWriteData':'UnityEngine.UIElements','FillRule':'UnityEngine.UIElements'}
    out=['#pragma warning disable','using UnityEngine; using UnityEngine.UI; using UnityEngine.EventSystems; using UnityEngine.Rendering; using TMPro;']
    allt=sorted(types|statics|extra)
    for t in allt:
        n=place.get(t,'UnityEngine')
        if t in generic: decl=f'public class {t}<T> {{ }}' if generic[t] else f'public class {t} {{ }} public class {t}<T> {{ }}'
        elif t.startswith('I') and t[1:2].isupper() and 'Handler' in t: decl=f'public interface {t} {{ }}'
        elif t in enums: decl=f'public enum {t} {{ }}'
        elif t in structs: decl=f'public struct {t} {{ }}'
        elif t in statics: decl=f'public static class {t} {{ }}'
        elif t.endswith('Attribute') or t in ('SerializeField','Tooltip','RuntimeInitializeOnLoadMethod','Header','Range','TextArea','HideInInspector','RequireComponent','DisallowMultipleComponent','ExecuteAlways','DefaultExecutionOrder','ContextMenu','Space'):
            decl=f'public class {t}Attribute : System.Attribute {{ public {t}Attribute(params object[] a) {{ }} }}'
        else: decl=f'public class {t} {{ }}'
        nss.setdefault(n,[]).append(decl)
    nss['UnityEngine.UIElements']+= ['public class Button { }']
    base='''public class Object { public string name; public HideFlags hideFlags; public static implicit operator bool(Object o) => o != null; public static void Destroy(Object o, float t = 0) { } public static void DestroyImmediate(Object o) { } public static T Instantiate<T>(T o) where T : Object => o; public static void DontDestroyOnLoad(Object o) { } public static T FindFirstObjectByType<T>() where T : Object => null; public static T FindAnyObjectByType<T>() where T : Object => null; public static T[] FindObjectsByType<T>() where T : Object => null; public static T[] FindObjectsByType<T>(FindObjectsSortMode m) where T : Object => null; public static T FindObjectOfType<T>() where T : Object => null; public int GetInstanceID() => 0; }
public class Component : Object { public Transform transform; public GameObject gameObject; public string tag; public T GetComponent<T>() => default(T); public T[] GetComponents<T>() => null; public T GetComponentInChildren<T>(bool b = false) => default(T); public T[] GetComponentsInChildren<T>(bool b = false) => null; public T GetComponentInParent<T>() => default(T); public bool TryGetComponent<T>(out T c) { c = default(T); return false; } public bool CompareTag(string t) => false; public void SendMessage(string m) { } }
public class Behaviour : Component { public bool enabled; public bool isActiveAndEnabled; }
public class MonoBehaviour : Behaviour { public Coroutine StartCoroutine(System.Collections.IEnumerator e) => null; public void StopCoroutine(Coroutine c) { } public void StopAllCoroutines() { } public void Invoke(string m, float t) { } public void CancelInvoke() { } }
public enum FindObjectsSortMode { None }
public enum HideFlags { None, HideAndDontSave, DontSave }'''
    nss['UnityEngine'] = [d for d in nss['UnityEngine'] if not any(d.startswith(f'public class {k} ') or d.startswith(f'public enum {k} ') or d.startswith(f'public static class {k} ') for k in ('Object','Component','Behaviour','MonoBehaviour','FindObjectsSortMode','HideFlags'))] + [base]
    inherit={'Transform':'Component','Rigidbody':'Component','Collider':'Component','BoxCollider':'Collider','SphereCollider':'Collider','CapsuleCollider':'Collider','MeshCollider':'Collider','ConfigurableJoint':'Joint','Joint':'Component','Renderer':'Component','MeshRenderer':'Renderer','SkinnedMeshRenderer':'Renderer','LineRenderer':'Renderer','MeshFilter':'Component','Camera':'Behaviour','Light':'Behaviour','AudioSource':'Behaviour','Canvas':'Behaviour','ParticleSystem':'Component','RectTransform':'Transform','GameObject':'Object','Material':'Object','Mesh':'Object','Shader':'Object','Texture':'Object','Texture2D':'Texture','RenderTexture':'Texture','AudioClip':'Object','ScriptableObject':'Object','Sprite':'Object','Font':'Object','ReflectionProbe':'Behaviour','Animator':'Behaviour','CharacterJoint':'Joint','FixedJoint':'Joint','SpringJoint':'Joint','RenderPipelineAsset':'ScriptableObject','UniversalRenderPipelineAsset':'RenderPipelineAsset','TMP_Text':'Graphic','TextMeshProUGUI':'TMP_Text','Graphic':'MonoBehaviour','Image':'Graphic','RawImage':'Graphic','Selectable':'MonoBehaviour','Button':'Selectable','Slider':'Selectable','Toggle':'Selectable','ScrollRect':'MonoBehaviour','LayoutElement':'MonoBehaviour','VerticalLayoutGroup':'MonoBehaviour','HorizontalLayoutGroup':'MonoBehaviour','ContentSizeFitter':'MonoBehaviour','CanvasScaler':'MonoBehaviour','GraphicRaycaster':'MonoBehaviour','Mask':'MonoBehaviour','RectMask2D':'MonoBehaviour','EventSystem':'MonoBehaviour','StandaloneInputModule':'MonoBehaviour','UIDocument':'MonoBehaviour','Volume':'MonoBehaviour','UniversalAdditionalCameraData':'MonoBehaviour','UniversalAdditionalLightData':'MonoBehaviour','VolumeProfile':'ScriptableObject','PanelSettings':'ScriptableObject','TMP_FontAsset':'ScriptableObject','Label':'VisualElement','ScrollView':'VisualElement','TextElement':'VisualElement'}
    for n in nss:
        nss[n]=[ (lambda d: d)(d) for d in nss[n]]
        newl=[]
        for d in nss[n]:
            for k,v in inherit.items():
                if d==f'public class {k} {{ }}': d=f'public class {k} : {v} {{ }}'
            newl.append(d)
        nss[n]=newl
    for n,ds in nss.items(): out.append(f'namespace {n} {{ '+'\n'.join(ds)+' }')
    open(OUT+'stub.cs','w').write('\n'.join(out))
def compile():
    r=subprocess.run(['mcs','-target:library','-out:'+OUT+'u.dll','-nowarn:0168,0219,0414,0649,0169,0162','-r:System.Runtime.Serialization.dll',OUT+'stub.cs']+files,capture_output=True,text=True)
    return r.stdout+r.stderr
for it in range(15):
    write(); out=compile()
    errs=[l for l in out.splitlines() if 'error CS' in l]
    new=set()
    for l in errs:
        m=re.search(r"CS0246: The type or namespace name `([^'<]*)",l)
        if m: new.add(m.group(1).split('.')[-1])
        m=re.search(r"CS0103: The name `([A-Z][A-Za-z0-9_]*)' does not exist",l)
        if m: statics.add(m.group(1))
        m=re.search(r"CS0234: The type or namespace name `([^']*)' does not exist in the namespace `([^']*)'",l)
        if m: new.add(m.group(1))
    added=new-types-statics
    types|=new
    if not added and it>2: break
# Nur Fehler, die keinen Unity-Platzhalter betreffen (die Platzhalter haben keine Mitglieder)
noise=re.compile(r"UnityEngine|TMPro|Unity\.Collections|CS0131|CS0119|CS0826|CS0841|CS1501|CS0411")
real=sorted({l.replace('./','',1) for l in out.splitlines() if 'error CS' in l and not noise.search(l)})
for l in real: print(l)
print(f"Unity-Code (Platzhalterprüfung): {len(real)} echte Fehler" + ("" if real else " — keine"))
sys.exit(1 if real else 0)
