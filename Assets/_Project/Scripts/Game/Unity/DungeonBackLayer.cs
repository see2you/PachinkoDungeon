using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PD.Game
{
    /// <summary>
    /// 던전 장면의 바닥 층 (HTML drawScene에서 캐릭터와 적보다 먼저 그리는 것: 벽, 타일 판, 횃불, 배수 방의 기운, 슬롯 테두리, 발밑의 그림자와 등급 고리, 적의 그림자).
    /// session이 캔버스에 적은 층 1을 <see cref="SceneMesh"/>로 삼각형으로 바꿔 세계의 메시로 그린다 (스프라이트보다 뒤: sortingOrder −100).
    /// 맨 밑에는 HTML 캔버스의 바탕(--cave-2에서 --cave로 가는 세로 그라데이션)의 장면 자리(y 206 ~ 522)를 깐다.
    /// 재질은 Resources/PD_VertexColor.shader(꼭짓점 색 × 그림, 빛 없음), 그림은 흰 그림과 그림자(sprites/shadow.png 28 × 10, 가장 가까운 화소) 둘.
    /// 색은 sRGB라 프로젝트가 Linear면 바꿔 넣는다. 안티에일리어싱은 없다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DungeonBackLayer : MonoBehaviour
    {
        /// <summary>판 좌표 → 세계 좌표 (CombatStage와 같은 것).</summary>
        public Func<double, double, Vector3> DesignToWorld = (x, y) => Vector3.zero;
        /// <summary>판 좌표 1의 화면 화소 (shadowBlur를 판 좌표로 바꾼다).</summary>
        public double DevicePerUnit = 2;

        readonly SceneMesh _scene = new SceneMesh();
        readonly List<Vector3> _pos = new List<Vector3>();
        readonly List<Color> _col = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _triColor = new List<int>(), _triImg = new List<int>();
        Mesh _mesh;
        MeshRenderer _renderer;
        Texture2D _white, _shadow;
        bool _linear;

        void Awake()
        {
            _mesh = new Mesh { name = "DungeonBack" };
            _mesh.MarkDynamic();
            _mesh.indexFormat = IndexFormat.UInt32;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sortingOrder = -100;
            _linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

            // 재질: Resources/PD_VertexColor.shader (그림 × 꼭짓점 색, 빛 없음). 없으면 스프라이트의 기본 재질을 베낀다
            Material baseMat;
            Shader sh = Resources.Load<Shader>("PD_VertexColor");
            if (sh != null) baseMat = new Material(sh);
            else
            {
                Debug.LogWarning("[PD] PD_VertexColor 셰이더가 없어 스프라이트 재질로 그린다");
                var probe = new GameObject("probe");
                baseMat = probe.AddComponent<SpriteRenderer>().sharedMaterial;
                Destroy(probe);
            }
            _white = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var w = new Color32[16];
            for (int i = 0; i < 16; i++) w[i] = new Color32(255, 255, 255, 255);
            _white.SetPixels32(w);
            _white.Apply();
            _shadow = ShadowTexture();
            var m0 = new Material(baseMat) { name = "DungeonBackColor", mainTexture = _white };
            var m1 = new Material(baseMat) { name = "DungeonBackShadow", mainTexture = _shadow };
            _renderer.sharedMaterials = new[] { m0, m1 };
        }

        /// <summary>HTML sprites/shadow.png (DungeonSession.ShadowPixels: 색 (20, 16, 28), 알파 70·105). 위가 0인 줄을 아래부터 넣는다.</summary>
        static Texture2D ShadowTexture()
        {
            var t = new Texture2D(28, 10, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "shadow" };
            var px = new Color32[28 * 10];
            for (int y = 0; y < 10; y++)
                for (int x = 0; x < 28; x++)
                {
                    char c = DungeonSession.ShadowPixels[y][x];
                    byte a = c == 'a' ? (byte)70 : c == 'b' ? (byte)105 : (byte)0;
                    px[(9 - y) * 28 + x] = new Color32(20, 16, 28, a);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>이번 프레임의 바닥 층 (session.Canvas.Cmds의 층 1).</summary>
        public void Show(List<CanvasCmd> cmds)
        {
            _scene.DevicePerUnit = DevicePerUnit;
            _scene.Build(cmds, 1);
            _pos.Clear();
            _col.Clear();
            _uv.Clear();
            _triColor.Clear();
            _triImg.Clear();
            // 바탕: 캔버스의 세로 그라데이션 (y 13에서 --cave-2, 661에서 --cave)의 장면 자리
            Color top = Lerp(0x22, 0x30, 0x6a, 0x12, 0x1a, 0x3a, (206 - 13) / 648.0), bottom = Lerp(0x22, 0x30, 0x6a, 0x12, 0x1a, 0x3a, (522 - 13) / 648.0);
            Quad(13, 206, 419, 522, top, bottom);
            foreach (SceneMesh.Vtx v in _scene.Tris) Vert(v, _triColor);
            foreach (SceneMesh.Vtx v in _scene.ImgTris) Vert(v, _triImg);
            _mesh.Clear();
            _mesh.SetVertices(_pos);
            _mesh.SetColors(_col);
            _mesh.SetUVs(0, _uv);
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(_triColor, 0);
            _mesh.SetTriangles(_triImg, 1);
            _mesh.RecalculateBounds();
        }

        Color Lerp(int r0, int g0, int b0, int r1, int g1, int b1, double k)
        {
            return Col((float)((r0 + (r1 - r0) * k) / 255), (float)((g0 + (g1 - g0) * k) / 255), (float)((b0 + (b1 - b0) * k) / 255), 1);
        }

        Color Col(float r, float g, float b, float a)
        {
            if (!_linear) return new Color(r, g, b, a);
            return new Color(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), a);
        }

        void Quad(double x0, double y0, double x1, double y1, Color top, Color bottom)
        {
            int i = _pos.Count;
            _pos.Add(DesignToWorld(x0, y0));
            _pos.Add(DesignToWorld(x1, y0));
            _pos.Add(DesignToWorld(x1, y1));
            _pos.Add(DesignToWorld(x0, y1));
            _col.Add(top);
            _col.Add(top);
            _col.Add(bottom);
            _col.Add(bottom);
            for (int k = 0; k < 4; k++) _uv.Add(new Vector2(0.5f, 0.5f));
            _triColor.Add(i);
            _triColor.Add(i + 1);
            _triColor.Add(i + 2);
            _triColor.Add(i);
            _triColor.Add(i + 2);
            _triColor.Add(i + 3);
        }

        void Vert(SceneMesh.Vtx v, List<int> tris)
        {
            tris.Add(_pos.Count);
            _pos.Add(DesignToWorld(v.X, v.Y));
            _col.Add(Col(v.R, v.G, v.B, v.A));
            _uv.Add(tris == _triImg ? new Vector2(v.U, 1 - v.V) : new Vector2(0.5f, 0.5f));
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_white != null) Destroy(_white);
            if (_shadow != null) Destroy(_shadow);
            if (_renderer != null)
                foreach (Material m in _renderer.sharedMaterials)
                    if (m != null) Destroy(m);
        }
    }
}
