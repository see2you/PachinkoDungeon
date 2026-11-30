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
        public static void DontDestroyOnLoad(Object target) { }
        public static void DestroyImmediate(Object obj) { }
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

    public class Behaviour : Component
    {
        public bool enabled { get; set; }
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(System.Collections.IEnumerator routine) { return null; }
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
    }

    public class Transform : Component
    {
        public Vector3 position { get; set; }
    }

    public struct Vector3
    {
        public Vector3(float x, float y, float z) { }
    }

    public struct Vector2Int
    {
        public Vector2Int(int x, int y) { }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1, 1, 1, 1); } }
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
    }

    public struct Rect
    {
        public float x { get { return 0; } set { } }
        public float y { get { return 0; } set { } }
        public float width { get { return 0; } set { } }
        public float height { get { return 0; } set { } }
    }

    public struct Mathf
    {
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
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
    }

    public sealed class Texture2D : Texture
    {
        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain) { }
        public Color32[] GetPixels32() { return null; }
        public void SetPixels32(Color32[] colors) { }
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
        public float orthographicSize { get; set; }
        public bool orthographic { get; set; }
        public Color backgroundColor { get; set; }
        public CameraClearFlags clearFlags { get; set; }
    }

    public class Font : Object
    {
    }

    public class Coroutine
    {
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
        public static string persistentDataPath { get { return null; } }
        public static string version { get { return null; } }
        public static int targetFrameRate { get; set; }
    }

    public static class Time
    {
        public static double realtimeSinceStartupAsDouble { get { return 0; } }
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

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
    }

    public class SceneManager
    {
        public static void LoadScene(string sceneName) { }
        public static void LoadScene(int sceneBuildIndex) { }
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
    }

    public interface IStyle
    {
        StyleEnum<Position> position { get; set; }
        StyleLength left { get; set; }
        StyleLength top { get; set; }
        StyleLength width { get; set; }
        StyleLength height { get; set; }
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

    public class Painter2D : IDisposable
    {
        public float lineWidth { get; set; }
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
    }

    public class Image : VisualElement
    {
        public Image() { }
        public Texture image { get; set; }
        public ScaleMode scaleMode { get; set; }
    }

    public class VisualElement
    {
        public string name { get; set; }
        public IStyle style { get { return null; } }
        public IResolvedStyle resolvedStyle { get { return null; } }
        public IPanel panel { get { return null; } }
        public Rect worldBound { get { return default(Rect); } }
        public PickingMode pickingMode { get; set; }
        public Rect contentRect { get { return default(Rect); } }
        public Action<MeshGenerationContext> generateVisualContent { get; set; }
        public void MarkDirtyRepaint() { }
        public void Add(VisualElement child) { }
        public void Clear() { }
        public void AddToClassList(string className) { }
        public void RemoveFromClassList(string className) { }
        public void EnableInClassList(string className, bool enable) { }
        public void SetEnabled(bool value) { }
    }

    public class TextElement : VisualElement
    {
        public virtual string text { get; set; }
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

    public class ScrollView : VisualElement
    {
        public ScrollView() { }
    }

    public sealed class UIDocument : MonoBehaviour
    {
        public PanelSettings panelSettings { get; set; }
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

    public sealed class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object { return null; }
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

    public sealed class TextureImporter : AssetImporter
    {
        public TextureImporterType textureType { get; set; }
        public bool alphaIsTransparency { get; set; }
        public bool mipmapEnabled { get; set; }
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
    }

    public class EditorBuildSettingsScene
    {
        public EditorBuildSettingsScene() { }
        public EditorBuildSettingsScene(string path, bool enabled) { }
    }

    public partial class EditorBuildSettings : UnityEngine.Object
    {
        public static EditorBuildSettingsScene[] scenes { get; set; }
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
