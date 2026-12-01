// 유니티 API의 빈 껍데기 (컴파일 확인용). 클라우드에는 유니티가 없어서 PD.Game의 Unity/ 폴더와 에디터 메뉴가
// 이 저장소가 쓰는 유니티 API의 이름과 모양대로 컴파일되는지만 본다. 동작은 없다. 게임에 들어가지 않는다.
// 이름과 모양은 유니티 6000.3.29f1의 C# 참고 소스(github.com/Unity-Technologies/UnityCsReference, 태그 6000.3.29f1)에서 옮겼다.
// PD.Game이나 에디터 메뉴가 새 유니티 API를 쓰면 여기에 같은 모양으로 더한다 (참고 소스에서 확인하고).
#pragma warning disable CS0660, CS0661, CS0067
using System;

namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; }
        public int GetInstanceID() { return 0; }
        public static void DontDestroyOnLoad(Object target) { }
        public static void DestroyImmediate(Object obj) { }
        public static void Destroy(Object obj) { }
        public static void Destroy(Object obj, float t) { }
        public static bool operator ==(Object x, Object y) { return ReferenceEquals(x, y); }
        public static bool operator !=(Object x, Object y) { return !ReferenceEquals(x, y); }
        public static implicit operator bool(Object exists) { return !ReferenceEquals(exists, null); }
    }

    public class Component : Object
    {
        public GameObject gameObject { get { return null; } }
        public Transform transform { get { return null; } }
        public T GetComponent<T>() { return default(T); }
    }

    public class Renderer : Component
    {
        public bool enabled { get; set; }
        public int sortingOrder { get; set; }
        public Material sharedMaterial { get; set; }
        public Material[] sharedMaterials { get; set; }
    }

    public class Shader : Object
    {
        public static Shader Find(string name) { return null; }
    }

    public sealed class Resources
    {
        public static T Load<T>(string path) where T : Object { return null; }
    }

    public class Material : Object
    {
        public Material(Shader shader) { }
        public Material(Material source) { }
        public Texture mainTexture { get; set; }
        public void SetFloat(string name, float value) { }
    }

    public sealed class Mesh : Object
    {
        public Mesh() { }
        public UnityEngine.Rendering.IndexFormat indexFormat { get; set; }
        public int subMeshCount { get; set; }
        public void MarkDynamic() { }
        public void Clear() { }
        public void SetVertices(System.Collections.Generic.List<Vector3> inVertices) { }
        public void SetColors(System.Collections.Generic.List<Color> inColors) { }
        public void SetUVs(int channel, System.Collections.Generic.List<Vector2> uvs) { }
        public void SetTriangles(System.Collections.Generic.List<int> triangles, int submesh) { }
        public void RecalculateBounds() { }
    }

    public sealed class MeshFilter : Component
    {
        public Mesh sharedMesh { get; set; }
    }

    public sealed class MeshRenderer : Renderer
    {
    }

    public enum ColorSpace
    {
        Uninitialized = -1,
        Gamma = 0,
        Linear = 1,
    }

    public sealed class QualitySettings : Object
    {
        public static ColorSpace activeColorSpace { get { return ColorSpace.Linear; } }
    }

    public class ColorUtility
    {
        public static bool TryParseHtmlString(string htmlString, out Color color) { color = default(Color); return false; }
    }

    public enum SpriteMeshType
    {
        FullRect = 0,
        Tight = 1,
    }

    public enum SpriteAlignment
    {
        Center = 0,
        TopLeft = 1,
        TopCenter = 2,
        TopRight = 3,
        LeftCenter = 4,
        RightCenter = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8,
        Custom = 9,
    }

    public sealed class Sprite : Object
    {
        public Rect rect { get { return default(Rect); } }
        public Vector2 pivot { get { return default(Vector2); } }
        public Texture2D texture { get { return null; } }
        public Rect textureRect { get { return default(Rect); } }
        public float pixelsPerUnit { get { return 0; } }
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot) { return null; }
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit) { return null; }
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit, uint extrude, SpriteMeshType meshType) { return null; }
    }

    public sealed class SpriteRenderer : Renderer
    {
        public Sprite sprite { get; set; }
        public Color color { get; set; }
        public bool flipX { get; set; }
        public bool flipY { get; set; }
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; }
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(System.Collections.IEnumerator routine) { return null; }
        public void StopCoroutine(Coroutine routine) { }
        public void Invoke(string methodName, float time) { }
        public void CancelInvoke(string methodName) { }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject { return null; }
    }

    public class TextAsset : Object
    {
        public string text { get { return null; } }
    }

    public sealed class GameObject : Object
    {
        public GameObject(string name) { }
        public string tag { get; set; }
        public Transform transform { get { return null; } }
        public T AddComponent<T>() where T : Component { return null; }
        public T GetComponent<T>() { return default(T); }
        public void SetActive(bool value) { }
        public bool activeSelf { get { return true; } }
    }

    public class Transform : Component, System.Collections.IEnumerable
    {
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; }
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public Vector3 TransformPoint(Vector3 position) { return position; }
        public System.Collections.IEnumerator GetEnumerator() { return null; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return default(Vector3); } }
        public static Vector3 one { get { return new Vector3(1, 1, 1); } }
        public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta) { return target; }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { return b; }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return a; }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return a; }
        public static Vector3 operator *(Vector3 a, float d) { return a; }
        public static Vector3 operator *(float d, Vector3 a) { return a; }
    }

    public struct Vector2Int
    {
        public Vector2Int(int x, int y) { }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; this.a = 1; }
        public static Color white { get { return new Color(1, 1, 1, 1); } }
        public static Color clear { get { return new Color(0, 0, 0, 0); } }
        public static Color Lerp(Color a, Color b, float t) { return a; }
        public static implicit operator Color32(Color c) { return default(Color32); }
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static float Distance(Vector2 a, Vector2 b) { return 0; }
        public static Vector2 zero { get { return default(Vector2); } }
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { return a; }
        public static Vector2 operator *(float d, Vector2 a) { return a; }
        public static Vector2 operator *(Vector2 a, float d) { return a; }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return a; }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return a; }
    }

    public struct Rect
    {
        public Rect(float x, float y, float width, float height) { }
        public static Rect MinMaxRect(float xmin, float ymin, float xmax, float ymax) { return default(Rect); }
        public static Rect zero { get { return default(Rect); } }
        public Vector2 min { get { return default(Vector2); } set { } }
        public float xMin { get { return 0; } set { } }
        public float yMin { get { return 0; } set { } }
        public float xMax { get { return 0; } set { } }
        public float yMax { get { return 0; } set { } }
        public float x { get { return 0; } set { } }
        public float y { get { return 0; } set { } }
        public float width { get { return 0; } set { } }
        public float height { get { return 0; } set { } }
    }

    public struct Mathf
    {
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static int Max(int a, int b) { return a > b ? a : b; }
        public static float Clamp(float value, float min, float max) { return value; }
        public static int Clamp(int value, int min, int max) { return value; }
        public static float Clamp01(float value) { return value; }
        public static int NextPowerOfTwo(int value) { return value; }
        public static float GammaToLinearSpace(float value) { return value; }
    }

    public enum TextAnchor
    {
        UpperLeft = 0,
        UpperCenter = 1,
        UpperRight = 2,
        MiddleLeft = 3,
        MiddleCenter = 4,
        MiddleRight = 5,
        LowerLeft = 6,
        LowerCenter = 7,
        LowerRight = 8,
    }

    public enum TextureWrapMode
    {
        Repeat = 0,
        Clamp = 1,
        Mirror = 2,
        MirrorOnce = 3,
    }

    public enum ScaleMode
    {
        StretchToFill = 0,
        ScaleAndCrop = 1,
        ScaleToFit = 2,
    }

    public enum TextureFormat
    {
        RGBA32 = 4,
    }

    public class Texture : Object
    {
        public virtual int width { get { return 0; } set { } }
        public virtual int height { get { return 0; } set { } }
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }
    }

    public sealed class Texture2D : Texture
    {
        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain) { }
        public Color32[] GetPixels32() { return null; }
        public void SetPixels32(Color32[] colors) { }
        public void SetPixel(int x, int y, Color color) { }
        public void LoadRawTextureData(byte[] data) { }
        public void Apply() { }
    }

    public static class ImageConversion
    {
        public static bool LoadImage(this Texture2D tex, byte[] data) { return true; }
        public static byte[] EncodeToPNG(this Texture2D tex) { return null; }
    }

    public enum CameraClearFlags
    {
        Skybox = 1,
        Color = 2,
        SolidColor = 2,
        Depth = 3,
        Nothing = 4,
    }

    public sealed class Camera : Behaviour
    {
        public static Camera main { get { return null; } }
        public float orthographicSize { get; set; }
        public bool orthographic { get; set; }
        public Color backgroundColor { get; set; }
        public CameraClearFlags clearFlags { get; set; }
    }

    public class Font : Object
    {
    }

    public class YieldInstruction
    {
    }

    public class Coroutine : YieldInstruction
    {
    }

    public class AsyncOperation : YieldInstruction
    {
        public bool isDone { get { return false; } }
        public float progress { get { return 0; } }
        public bool allowSceneActivation { get; set; }
    }

    public enum FilterMode
    {
        Point = 0,
        Bilinear = 1,
        Trilinear = 2,
    }

    public sealed class Screen
    {
        public static int width { get { return 0; } }
        public static int height { get { return 0; } }
    }

    public sealed class AudioListener : Behaviour
    {
    }

    public static class Application
    {
        public static bool isEditor { get { return false; } }
        public static string persistentDataPath { get { return null; } }
        public static string version { get { return null; } }
        public static int targetFrameRate { get; set; }
        public static bool isBatchMode { get { return false; } }
        public static string unityVersion { get { return null; } }
    }

    public static class Time
    {
        public static double realtimeSinceStartupAsDouble { get { return 0; } }
        public static float deltaTime { get { return 0; } }
        public static float unscaledDeltaTime { get { return 0; } }
        public static int frameCount { get { return 0; } }
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
        public static void LogException(Exception exception) { }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class SerializeField : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = true)]
    public sealed class RequireComponent : Attribute
    {
        public RequireComponent(Type requiredComponent) { }
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class DisallowMultipleComponent : Attribute
    {
    }

    public enum RuntimeInitializeLoadType
    {
        AfterSceneLoad = 0,
        BeforeSceneLoad = 1,
        AfterAssembliesLoaded = 2,
        BeforeSplashScreen = 3,
        SubsystemRegistration = 4,
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute() { }
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) { }
    }
}

namespace UnityEngine.Rendering
{
    public enum IndexFormat
    {
        UInt16 = 0,
        UInt32 = 1,
    }

    public enum BlendMode
    {
        Zero = 0,
        One = 1,
        DstColor = 2,
        SrcColor = 3,
        OneMinusDstColor = 4,
        SrcAlpha = 5,
        OneMinusSrcColor = 6,
        DstAlpha = 7,
        OneMinusDstAlpha = 8,
        SrcAlphaSaturate = 9,
        OneMinusSrcAlpha = 10,
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string name { get { return null; } }
    }

    public class SceneManager
    {
        public static void LoadScene(string sceneName) { }
        public static void LoadScene(int sceneBuildIndex) { }
        public static AsyncOperation LoadSceneAsync(string sceneName) { return null; }
        public static Scene GetActiveScene() { return default(Scene); }
    }
}

namespace UnityEngine.UIElements
{
    public enum Position
    {
        Relative,
        Absolute,
    }

    public enum PickingMode
    {
        Position,
        Ignore,
    }

    public struct StyleLength
    {
        public static implicit operator StyleLength(float v) { return default(StyleLength); }
        public static implicit operator StyleLength(Length v) { return default(StyleLength); }
    }

    public struct StyleFloat
    {
        public static implicit operator StyleFloat(float v) { return default(StyleFloat); }
    }

    public struct StyleColor
    {
        public static implicit operator StyleColor(Color v) { return default(StyleColor); }
    }

    public struct Scale
    {
        public Scale(Vector2 scale) { }
        public Scale(Vector3 scale) { }
    }

    public struct StyleScale
    {
        public StyleScale(Scale v) { }
        public static implicit operator StyleScale(Scale v) { return default(StyleScale); }
    }

    // 폰 고칠 것 4 (CanvasLabels: 바깥선의 비낌): Style/Translate.cs, StyleTranslate.cs
    public struct Translate
    {
        public Translate(Length x, Length y) { }
        public Translate(Length x, Length y, float z) { }
    }

    public struct StyleTranslate
    {
        public static implicit operator StyleTranslate(Translate v) { return default(StyleTranslate); }
    }

    // 폰 고칠 것 3 (Ui.MobileScroll): VisualElementScheduler.cs
    public interface IVisualElementScheduledItem
    {
        void ExecuteLater(long delayMs);
        IVisualElementScheduledItem StartingIn(long delayMs);
    }

    public interface IVisualElementScheduler
    {
        IVisualElementScheduledItem Execute(Action updateEvent);
    }

    public struct StyleBackground
    {
        public StyleBackground(Background v) { }
        public StyleBackground(Texture2D v) { }
        public StyleBackground(Sprite v) { }
    }

    public interface IManipulator
    {
        VisualElement target { get; set; }
    }

    public abstract class Manipulator : IManipulator
    {
        public VisualElement target { get; set; }
    }

    public abstract class PointerManipulator : MouseManipulator
    {
    }

    public abstract class MouseManipulator : Manipulator
    {
    }

    public class Clickable : PointerManipulator
    {
        public Clickable(Action handler) { }
        public Clickable(Action handler, long delay, long interval) { }
        public event Action clicked;
    }

    public static class VisualElementExtensions
    {
        public static void AddManipulator(this VisualElement ele, IManipulator manipulator) { }
        public static void RemoveManipulator(this VisualElement ele, IManipulator manipulator) { }
    }

    public enum FlexDirection
    {
        Column,
        ColumnReverse,
        Row,
        RowReverse,
    }

    public enum Align
    {
        Auto,
        FlexStart,
        Center,
        FlexEnd,
        Stretch,
    }

    public enum Justify
    {
        FlexStart,
        Center,
        FlexEnd,
        SpaceBetween,
        SpaceAround,
        SpaceEvenly,
    }

    public enum DisplayStyle
    {
        Flex,
        None,
    }

    public struct StyleEnum<T> where T : struct, IConvertible
    {
        public static implicit operator StyleEnum<T>(T v) { return default(StyleEnum<T>); }
    }

    public struct FontDefinition
    {
        public Font font { get { return null; } set { } }
    }

    public interface IResolvedStyle
    {
        Color backgroundColor { get; }
        Color color { get; }
        float width { get; }
        float height { get; }
        FontDefinition unityFontDefinition { get; }
    }

    public interface IPanel
    {
        VisualElement visualTree { get; }
    }

    public interface IEventHandler
    {
    }

    public enum TrickleDown
    {
        NoTrickleDown = 0,
        TrickleDown = 1,
    }

    public interface IStyle
    {
        StyleEnum<Position> position { get; set; }
        StyleLength left { get; set; }
        StyleLength top { get; set; }
        StyleLength right { get; set; }
        StyleLength bottom { get; set; }
        StyleLength width { get; set; }
        StyleLength height { get; set; }
        StyleLength marginRight { get; set; }
        StyleLength paddingLeft { get; set; }
        StyleLength paddingRight { get; set; }
        StyleLength fontSize { get; set; }
        StyleEnum<TextAnchor> unityTextAlign { get; set; }
        StyleScale scale { get; set; }
        StyleTranslate translate { get; set; }
        StyleFloat unityTextOutlineWidth { get; set; }
        StyleColor unityTextOutlineColor { get; set; }
        StyleColor backgroundColor { get; set; }
        StyleBackground backgroundImage { get; set; }
        StyleColor color { get; set; }
        StyleFloat opacity { get; set; }
        StyleEnum<FlexDirection> flexDirection { get; set; }
        StyleEnum<Align> alignItems { get; set; }
        StyleEnum<Justify> justifyContent { get; set; }
        StyleEnum<DisplayStyle> display { get; set; }
        StyleFloat borderTopWidth { get; set; }
        StyleFloat borderBottomWidth { get; set; }
        StyleFloat borderLeftWidth { get; set; }
        StyleFloat borderRightWidth { get; set; }
        StyleColor borderTopColor { get; set; }
        StyleColor borderBottomColor { get; set; }
        StyleColor borderLeftColor { get; set; }
        StyleColor borderRightColor { get; set; }
    }

    public enum LengthUnit
    {
        Pixel,
        Percent,
    }

    public struct Length
    {
        public Length(float value, LengthUnit unit) { }
        public static implicit operator Length(float value) { return default(Length); }
    }

    public enum FillRule
    {
        NonZero,
        OddEven,
    }

    public enum ArcDirection
    {
        Clockwise,
        CounterClockwise,
    }

    public struct Angle
    {
        public Angle(float value) { }
        public static Angle Degrees(float value) { return default(Angle); }
    }

    public enum LineCap
    {
        Butt,
        Round,
    }

    public enum LineJoin
    {
        Miter,
        Bevel,
        Round,
    }

    public class Painter2D : IDisposable
    {
        public float lineWidth { get; set; }
        public LineCap lineCap { get; set; }
        public LineJoin lineJoin { get; set; }
        public Color strokeColor { get; set; }
        public Color fillColor { get; set; }
        public void BeginPath() { }
        public void ClosePath() { }
        public void MoveTo(Vector2 pos) { }
        public void LineTo(Vector2 pos) { }
        public void Arc(Vector2 center, float radius, Angle startAngle, Angle endAngle, ArcDirection direction = ArcDirection.Clockwise) { }
        public void BezierCurveTo(Vector2 p1, Vector2 p2, Vector2 p3) { }
        public void QuadraticCurveTo(Vector2 p1, Vector2 p2) { }
        public void Stroke() { }
        public void Fill(FillRule fillRule = FillRule.NonZero) { }
        public void Dispose() { }
    }

    public class MeshGenerationContext
    {
        public VisualElement visualElement { get { return null; } }
        public Painter2D painter2D { get { return null; } }
        public MeshWriteData Allocate(int vertexCount, int indexCount, Texture texture = null) { return null; }
    }

    public struct Vertex
    {
        public const float nearZ = -1;
        public Vector3 position;
        public Color32 tint;
        public Vector2 uv;
    }

    public class MeshWriteData
    {
        public Rect uvRegion { get { return default(Rect); } }
        public void SetAllVertices(Vertex[] vertices) { }
        public void SetAllIndices(ushort[] indices) { }
    }

    public delegate void EventCallback<in TEventType>(TEventType evt);

    public abstract class EventBase
    {
        public IEventHandler target { get { return null; } }
    }

    public abstract class PointerEventBase<T> : EventBase
    {
        public int pointerId { get { return 0; } }
        public Vector3 position { get { return default(Vector3); } }
    }

    public sealed class PointerDownEvent : PointerEventBase<PointerDownEvent> { }
    public sealed class PointerUpEvent : PointerEventBase<PointerUpEvent> { }
    public sealed class PointerCancelEvent : PointerEventBase<PointerCancelEvent> { }

    public sealed class PointerCaptureOutEvent : EventBase
    {
        public int pointerId { get { return 0; } }
    }

    public static class UQueryExtensions
    {
        public static VisualElement Q(this VisualElement e, string name = null, string className = null) { return null; }
    }

    public static class PointerCaptureHelper
    {
        public static void CapturePointer(this VisualElement handler, int pointerId) { }
        public static void ReleasePointer(this VisualElement handler, int pointerId) { }
    }

    public class Image : VisualElement
    {
        public Image() { }
        public Texture image { get; set; }
        public Sprite sprite { get; set; }
        public ScaleMode scaleMode { get; set; }
    }

    public class VisualElement
    {
        public string name { get; set; }
        public IStyle style { get { return null; } }
        public IResolvedStyle resolvedStyle { get { return null; } }
        public IPanel panel { get { return null; } }
        public VisualElement parent { get { return null; } }
        public Rect worldBound { get { return default(Rect); } }
        public PickingMode pickingMode { get; set; }
        public Rect contentRect { get { return default(Rect); } }
        public Action<MeshGenerationContext> generateVisualContent { get; set; }
        public void RegisterCallback<TEventType>(EventCallback<TEventType> callback, TrickleDown useTrickleDown = TrickleDown.NoTrickleDown) where TEventType : EventBase { }
        public System.Collections.Generic.IEnumerable<VisualElement> Children() { return null; }
        public System.Collections.Generic.IEnumerable<string> GetClasses() { return null; }
        public void MarkDirtyRepaint() { }
        public void Add(VisualElement child) { }
        public void Clear() { }
        public void AddToClassList(string className) { }
        public void RemoveFromClassList(string className) { }
        public void EnableInClassList(string className, bool enable) { }
        public void SetEnabled(bool value) { }
        public IVisualElementScheduler schedule { get { return null; } }
    }

    public class TextElement : VisualElement
    {
        public virtual string text { get; set; }
        public bool enableRichText { get; set; }
    }

    public class Label : TextElement
    {
        public Label() { }
        public Label(string text) { }
    }

    public struct Background
    {
    }

    public class Button : TextElement
    {
        public Button() { }
        public Button(Background iconImage, Action clickEvent = null) { }
        public Button(Action clickEvent) { }
        public event Action clicked;
    }

    // 폰 고칠 것 3 (Ui.Scroll): Controls/ScrollView.cs, Controls/Scroller.cs
    public enum ScrollViewMode
    {
        Vertical,
        Horizontal,
        VerticalAndHorizontal,
    }

    public enum ScrollerVisibility
    {
        Auto,
        AlwaysVisible,
        Hidden,
    }

    public class Scroller : VisualElement
    {
        public event Action<float> valueChanged;
        void Unused() { valueChanged?.Invoke(0); }
    }

    public class ScrollView : VisualElement
    {
        public enum TouchScrollBehavior
        {
            Unrestricted,
            Elastic,
            Clamped,
        }

        public ScrollView() { }
        public ScrollView(ScrollViewMode scrollViewMode) { }
        public TouchScrollBehavior touchScrollBehavior { get; set; }
        public float elasticity { get; set; }
        public float scrollDecelerationRate { get; set; }
        public ScrollerVisibility horizontalScrollerVisibility { get; set; }
        public ScrollerVisibility verticalScrollerVisibility { get; set; }
        public Scroller verticalScroller { get { return null; } }
    }

    public sealed class UIDocument : MonoBehaviour
    {
        public PanelSettings panelSettings { get; set; }
        public float sortingOrder { get; set; }
        public VisualElement rootVisualElement { get { return null; } }
    }

    public class StyleSheet : ScriptableObject
    {
    }

    public class ThemeStyleSheet : StyleSheet
    {
    }

    public enum PanelScaleMode
    {
        ConstantPixelSize,
        ConstantPhysicalSize,
        ScaleWithScreenSize,
    }

    public enum PanelScreenMatchMode
    {
        MatchWidthOrHeight,
        Shrink,
        Expand,
    }

    public class PanelSettings : ScriptableObject
    {
        public ThemeStyleSheet themeStyleSheet { get; set; }
        public PanelScaleMode scaleMode { get; set; }
        public Vector2Int referenceResolution { get; set; }
        public PanelScreenMatchMode screenMatchMode { get; set; }
        public float match { get; set; }
    }
}

namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MenuItem : Attribute
    {
        public MenuItem(string itemName) { }
        public MenuItem(string itemName, bool isValidateFunction) { }
        public MenuItem(string itemName, bool isValidateFunction, int priority) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class InitializeOnLoadAttribute : Attribute
    {
    }

    public static class SessionState
    {
        public static bool GetBool(string key, bool defaultValue) { return defaultValue; }
        public static void SetBool(string key, bool value) { }
    }

    public sealed class EditorApplication
    {
        public delegate void CallbackFunction();
        public static CallbackFunction delayCall;
        public static bool isPlaying { get { return false; } set { } }
        public static bool isCompiling { get { return false; } }
    }

    public struct GUID
    {
        public static GUID Generate() { return default(GUID); }
    }

    public class SerializedProperty
    {
        public UnityEngine.Object objectReferenceValue { get; set; }
    }

    public class SerializedObject : IDisposable
    {
        public SerializedObject(UnityEngine.Object obj) { }
        public SerializedProperty FindProperty(string propertyPath) { return null; }
        public bool ApplyModifiedPropertiesWithoutUndo() { return true; }
        public void Dispose() { }
    }

    public sealed class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object { return null; }
        public static UnityEngine.Object LoadMainAssetAtPath(string assetPath) { return null; }
        public static UnityEngine.Object[] LoadAllAssetRepresentationsAtPath(string assetPath) { return null; }
        public static Type GetMainAssetTypeAtPath(string assetPath) { return null; }
        public static bool DeleteAsset(string path) { return true; }
        public static string AssetPathToGUID(string path) { return null; }
        public static void ImportAsset(string path) { }
        public static void CreateAsset(UnityEngine.Object asset, string path) { }
        public static void SaveAssets() { }
        public static void Refresh() { }
        public static bool IsValidFolder(string path) { return false; }
        public static string CreateFolder(string parentFolder, string newFolderName) { return null; }
        public static string[] FindAssets(string filter, string[] searchInFolders) { return null; }
        public static string GUIDToAssetPath(string guid) { return null; }
    }

    public class AssetImporter : UnityEngine.Object
    {
        public static AssetImporter GetAtPath(string path) { return null; }
        public void SaveAndReimport() { }
    }

    public enum TextureImporterType
    {
        Default = 0,
        NormalMap = 1,
        GUI = 2,
        Sprite = 8,
    }

    public enum SpriteImportMode
    {
        None = 0,
        Single = 1,
        Multiple = 2,
        Polygon = 3,
    }

    public enum TextureImporterNPOTScale
    {
        None = 0,
        ToNearest = 1,
        ToLarger = 2,
        ToSmaller = 3,
    }

    public enum TextureImporterCompression
    {
        Uncompressed = 0,
        Compressed = 1,
        CompressedHQ = 2,
        CompressedLQ = 3,
    }

    public sealed class TextureImporterSettings
    {
        public UnityEngine.SpriteMeshType spriteMeshType { get; set; }
    }

    public sealed class TextureImporter : AssetImporter
    {
        public TextureImporterType textureType { get; set; }
        public bool alphaIsTransparency { get; set; }
        public bool mipmapEnabled { get; set; }
        public SpriteImportMode spriteImportMode { get; set; }
        public float spritePixelsPerUnit { get; set; }
        public UnityEngine.TextureWrapMode wrapMode { get; set; }
        public TextureImporterNPOTScale npotScale { get; set; }
        public TextureImporterCompression textureCompression { get; set; }
        public int maxTextureSize { get; set; }
        public void GetSourceTextureWidthAndHeight(out int width, out int height) { width = 0; height = 0; }
        public void ReadTextureSettings(TextureImporterSettings dest) { }
        public void SetTextureSettings(TextureImporterSettings src) { }
    }

    public sealed class EditorPrefs
    {
        public static string GetString(string key, string defaultValue) { return defaultValue; }
        public static void SetString(string key, string value) { }
    }

    public sealed class EditorUtility
    {
        public static void SetDirty(UnityEngine.Object target) { }
        public static string OpenFolderPanel(string title, string folder, string defaultName) { return null; }
        public static bool DisplayDialog(string title, string message, string ok) { return true; }
        public static bool DisplayDialog(string title, string message, string ok, string cancel) { return true; }
        public static void RevealInFinder(string path) { }
    }

    public class EditorBuildSettingsScene
    {
        public EditorBuildSettingsScene() { }
        public EditorBuildSettingsScene(string path, bool enabled) { }
        public bool enabled { get; set; }
        public string path { get; set; }
    }

    // U6-a Android 빌드 (PdAndroidBuild): PlayerSettings, PlayerSettingsAndroid, BuildPipeline, EditorUserBuildSettings의 참고 소스에서
    public enum BuildTarget
    {
        NoTarget = -2,
        StandaloneOSX = 2,
        Android = 13,
    }

    public enum BuildTargetGroup
    {
        Unknown = 0,
        Standalone = 1,
        Android = 7,
    }

    [Flags]
    public enum BuildOptions
    {
        None = 0,
        Development = 1 << 0,
        AutoRunPlayer = 1 << 2,
        CompressWithLz4HC = 1 << 19,
    }

    public struct BuildPlayerOptions
    {
        public string[] scenes { get; set; }
        public string locationPathName { get; set; }
        public string assetBundleManifestPath { get; set; }
        public BuildTargetGroup targetGroup { get; set; }
        public BuildTarget target { get; set; }
        public int subtarget { get; set; }
        public BuildOptions options { get; set; }
        public string[] extraScriptingDefines { get; set; }
    }

    public class BuildPipeline
    {
        public static bool isBuildingPlayer { get { return false; } }
        public static UnityEditor.Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions buildPlayerOptions) { return null; }
    }

    public partial class EditorUserBuildSettings : UnityEngine.Object
    {
        public static BuildTarget activeBuildTarget { get { return BuildTarget.NoTarget; } }
        public static bool buildAppBundle { get; set; }
        public static bool SwitchActiveBuildTarget(UnityEditor.Build.NamedBuildTarget namedBuildTarget, BuildTarget target) { return true; }
    }

    [Flags]
    public enum AndroidArchitecture : uint
    {
        None = 0,
        ARMv7 = 1 << 0,
        ARM64 = 1 << 1,
        X86_64 = 1 << 3,
        All = 0xffffffff,
    }

    public enum AndroidSdkVersions
    {
        AndroidApiLevelAuto = 0,
        AndroidApiLevel25 = 25,
        AndroidApiLevel26 = 26,
    }

    public enum ScriptingImplementation
    {
        Mono2x = 0,
        IL2CPP = 1,
    }

    public enum UIOrientation
    {
        Portrait = 0,
        PortraitUpsideDown = 1,
        LandscapeRight = 2,
        LandscapeLeft = 3,
        AutoRotation = 4,
    }

    public enum InsecureHttpOption
    {
        NotAllowed = 0,
        DevelopmentOnly = 1,
        AlwaysAllowed = 2,
    }

    public enum TextureCompressionFormat
    {
        Unknown = 0,
        ETC = 1,
        ETC2 = 2,
        ASTC = 3,
        DXTC = 5,
        BPTC = 6,
        DXTC_RGTC = 7,
    }

    public sealed partial class PlayerSettings : UnityEngine.Object
    {
        public static string productName { get; set; }
        public static string bundleVersion { get; set; }
        public static UnityEngine.ColorSpace colorSpace { get; set; }
        public static UIOrientation defaultInterfaceOrientation { get; set; }
        public static InsecureHttpOption insecureHttpOption { get; set; }
        public static string GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget buildTarget) { return null; }
        public static ScriptingImplementation GetScriptingBackend(UnityEditor.Build.NamedBuildTarget buildTarget) { return ScriptingImplementation.Mono2x; }

        public sealed partial class Android
        {
            public static int bundleVersionCode { get; set; }
            public static AndroidSdkVersions minSdkVersion { get; set; }
            public static AndroidSdkVersions targetSdkVersion { get; set; }
            public static AndroidArchitecture targetArchitectures { get; set; }
            public static TextureCompressionFormat[] textureCompressionFormats { get; set; }
            public static bool useCustomKeystore { get; set; }
            public static string keystoreName { get; set; }
            public static string keystorePass { get; set; }
            public static string keyaliasName { get; set; }
            public static string keyaliasPass { get; set; }
        }
    }

    public partial class EditorBuildSettings : UnityEngine.Object
    {
        public static EditorBuildSettingsScene[] scenes { get; set; }
    }
}

namespace UnityEditor.Build
{
    public struct NamedBuildTarget
    {
        public static readonly NamedBuildTarget Android = default(NamedBuildTarget);
        public string TargetName { get { return null; } }
    }
}

namespace UnityEditor.Build.Reporting
{
    public enum BuildResult
    {
        Unknown = 0,
        Succeeded = 1,
        Failed = 2,
        Cancelled = 3,
    }

    public struct BuildSummary
    {
        public string outputPath { get { return null; } }
        public ulong totalSize { get { return 0; } }
        public TimeSpan totalTime { get { return TimeSpan.Zero; } }
        public int totalErrors { get { return 0; } }
        public int totalWarnings { get { return 0; } }
        public BuildResult result { get { return BuildResult.Unknown; } }
    }

    public sealed class BuildReport : UnityEngine.Object
    {
        public BuildSummary summary { get { return default(BuildSummary); } }
    }
}

namespace UnityEditor.Build.Profile
{
    public sealed partial class BuildProfile : UnityEngine.ScriptableObject
    {
        public static BuildProfile GetActiveBuildProfile() { return null; }
    }
}

namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup
    {
        EmptyScene = 0,
        DefaultGameObjects = 1,
    }

    public enum NewSceneMode
    {
        Single = 0,
        Additive = 1,
    }

    public enum OpenSceneMode
    {
        Single = 0,
        Additive = 1,
        AdditiveWithoutLoading = 2,
    }

    public sealed class EditorSceneManager
    {
        public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup setup, NewSceneMode mode = NewSceneMode.Single) { return default(UnityEngine.SceneManagement.Scene); }
        public static bool SaveScene(UnityEngine.SceneManagement.Scene scene, string dstScenePath = "", bool saveAsCopy = false) { return true; }
        public static UnityEngine.SceneManagement.Scene OpenScene(string scenePath, OpenSceneMode mode = OpenSceneMode.Single) { return default(UnityEngine.SceneManagement.Scene); }
        public static bool SaveCurrentModifiedScenesIfUserWantsTo() { return true; }
    }
}

namespace UnityEngine.ResourceManagement.AsyncOperations
{
    public enum AsyncOperationStatus
    {
        None,
        Succeeded,
        Failed,
    }

    public struct AsyncOperationHandle
    {
        public bool IsValid() { return false; }
    }

    public struct AsyncOperationHandle<TObject>
    {
        public event Action<AsyncOperationHandle<TObject>> Completed;
        public AsyncOperationStatus Status { get { return AsyncOperationStatus.None; } }
        public TObject Result { get { return default(TObject); } }
        public Exception OperationException { get { return null; } }
        public bool IsValid() { return false; }
        public static implicit operator AsyncOperationHandle(AsyncOperationHandle<TObject> obj) { return default(AsyncOperationHandle); }
    }
}

namespace UnityEngine.AddressableAssets
{
    using UnityEngine.ResourceManagement.AsyncOperations;

    public static class Addressables
    {
        public static AsyncOperationHandle<TObject> LoadAssetAsync<TObject>(object key) { return default(AsyncOperationHandle<TObject>); }
        public static void Release<TObject>(AsyncOperationHandle<TObject> handle) { }
        public static void Release(AsyncOperationHandle handle) { }
    }
}

namespace UnityEditor.AddressableAssets.Settings
{
    using System.Collections.Generic;

    public class AddressableAssetGroupSchema : UnityEngine.ScriptableObject
    {
    }

    public class ProfileValueReference
    {
        public bool SetVariableByName(AddressableAssetSettings settings, string profileVariableName) { return true; }
        public string GetValue(AddressableAssetSettings settings) { return null; }
        public string GetName(AddressableAssetSettings settings) { return null; }
    }

    public class AddressableAssetEntry
    {
        public string address { get; set; }
        public bool SetLabel(string label, bool enable, bool force = false, bool postEvent = true) { return true; }
    }

    public class AddressableAssetGroup : UnityEngine.ScriptableObject
    {
        public TSchema GetSchema<TSchema>() where TSchema : AddressableAssetGroupSchema { return null; }
        public virtual string Name { get { return null; } set { } }
        public virtual ICollection<AddressableAssetEntry> entries { get { return null; } }
    }

    public class AddressableAssetSettings : UnityEngine.ScriptableObject
    {
        public bool BuildRemoteCatalog { get; set; }
        public ProfileValueReference RemoteCatalogLoadPath { get { return null; } }
        public List<AddressableAssetGroup> groups { get { return null; } }
        public static void BuildPlayerContent(out UnityEditor.AddressableAssets.Build.AddressablesPlayerBuildResult result) { result = null; }
        public AddressableAssetGroup FindGroup(string name) { return null; }
        public AddressableAssetGroup CreateGroup(string groupName, bool setAsDefaultGroup, bool readOnly, bool postEvent, List<AddressableAssetGroupSchema> schemasToCopy, params Type[] types) { return null; }
        public void AddLabel(string label, bool postEvent = true) { }
        public AddressableAssetEntry CreateOrMoveEntry(string guid, AddressableAssetGroup targetParent, bool readOnly = false, bool postEvent = true) { return null; }
    }
}

namespace UnityEditor.AddressableAssets.Settings.GroupSchemas
{
    public class BundledAssetGroupSchema : UnityEditor.AddressableAssets.Settings.AddressableAssetGroupSchema
    {
        public enum BundlePackingMode
        {
            PackTogether,
            PackSeparately,
            PackTogetherByLabel,
        }

        public UnityEditor.AddressableAssets.Settings.ProfileValueReference BuildPath { get { return null; } }
        public UnityEditor.AddressableAssets.Settings.ProfileValueReference LoadPath { get { return null; } }
        public BundlePackingMode BundleMode { get; set; }
        public bool IncludeInBuild { get; set; }
    }

    public class ContentUpdateGroupSchema : UnityEditor.AddressableAssets.Settings.AddressableAssetGroupSchema
    {
        public bool StaticContent { get; set; }
    }
}

namespace UnityEditor.AddressableAssets.Build
{
    public class AddressableAssetBuildResult
    {
        public double Duration { get; set; }
        public int LocationCount { get; set; }
        public string Error { get; set; }
        public string OutputPath { get; set; }
    }

    public class AddressablesPlayerBuildResult : AddressableAssetBuildResult
    {
    }

    public static class ContentUpdateScript
    {
        public static string GetContentStateDataPath(bool browse) { return null; }
    }
}

namespace UnityEditor.AddressableAssets
{
    public class AddressableAssetSettingsDefaultObject : UnityEngine.ScriptableObject
    {
        public static UnityEditor.AddressableAssets.Settings.AddressableAssetSettings Settings { get { return null; } set { } }
        public static UnityEditor.AddressableAssets.Settings.AddressableAssetSettings GetSettings(bool create) { return null; }
    }
}

namespace UnityEditor.U2D.Sprites
{
    using System.Collections.Generic;

    public class SpriteRect
    {
        public string name { get; set; }
        public UnityEditor.GUID spriteID { get; set; }
        public UnityEngine.Rect rect { get; set; }
        public UnityEngine.SpriteAlignment alignment { get; set; }
        public UnityEngine.Vector2 pivot { get; set; }
    }

    public struct SpriteNameFileIdPair
    {
        public SpriteNameFileIdPair(string name, UnityEditor.GUID fileId) { }
    }

    public interface ISpriteNameFileIdDataProvider
    {
        IEnumerable<SpriteNameFileIdPair> GetNameFileIdPairs();
        void SetNameFileIdPairs(IEnumerable<SpriteNameFileIdPair> nameFileIdPairs);
    }

    public interface ISpriteEditorDataProvider
    {
        void InitSpriteEditorDataProvider();
        SpriteRect[] GetSpriteRects();
        void SetSpriteRects(SpriteRect[] spriteRects);
        void Apply();
        T GetDataProvider<T>() where T : class;
    }

    public class SpriteDataProviderFactories
    {
        public void Init() { }
        public ISpriteEditorDataProvider GetSpriteEditorDataProviderFromObject(UnityEngine.Object obj) { return null; }
    }
}

// Addressables 2.10의 플레이어 빌드 훅 (이름 공간이 없다: Editor/Build/AddressablesPlayerBuildProcessor.cs)
public class AddressablesPlayerBuildProcessor
{
    public static Func<UnityEditor.AddressableAssets.Settings.AddressableAssetSettings, UnityEditor.AddressableAssets.Build.AddressablesPlayerBuildResult> BuildAddressablesOverride { get; set; }
}
