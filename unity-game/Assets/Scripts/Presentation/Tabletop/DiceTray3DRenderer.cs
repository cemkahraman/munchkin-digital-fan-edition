using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Munchkin.Presentation.Tabletop
{
    /// <summary>
    /// Isolated on-demand 3D URP RenderTexture rig rendering the Sculta-carved MunchkinDie3D.obj
    /// bouncing inside an emerald-felt tray and landing strictly on the server-authoritative face (1..6).
    /// Camera stays disabled and renders only on active roll frames (0.00 ms idle GPU cost).
    /// </summary>
    public sealed class DiceTray3DRenderer : IDisposable
    {
        private const int DiceLayer = 30;
        private const int TextureSize = 192;

        private GameObject _rigRoot;
        private Camera _camera;
        private Transform _dicePivot;
        private Transform _diceMeshChild;
        private Transform _shadowDisc;
        private RenderTexture _renderTexture;
        private Material _ivoryMat;
        private Material _shadowMat;
        private Mesh _dieVertexColoredMesh;
        private Texture2D _shadowTex;
        private bool _gpuAvailable;
        private bool _initialized;

        private int _currentNaturalTop = 1;
        private Quaternion _bakedEndRot = Quaternion.identity;
        private Vector3 _tossStartOffset;
        private Vector3 _spinAxis;

        public Texture RenderTarget => _renderTexture;

        public bool EnsureInitialized()
        {
            if (_initialized) return _gpuAvailable && _renderTexture != null;
            _initialized = true;
            _gpuAvailable = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (!_gpuAvailable) return false;

            var diePrefab = Resources.Load<GameObject>("Dice/MunchkinDie3D");
            if (diePrefab == null)
            {
                _gpuAvailable = false;
                return false;
            }

            _renderTexture = new RenderTexture(TextureSize, TextureSize, 16, RenderTextureFormat.ARGB32)
            {
                name = "Munchkin3DDiceTrayRT",
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear
            };
            _renderTexture.Create();

            _rigRoot = new GameObject("MunchkinDiceTray3DRig")
            {
                hideFlags = HideFlags.HideAndDontSave,
                layer = DiceLayer
            };
            _rigRoot.transform.position = new Vector3(0f, -450f, 0f);

            // Dedicated camera (disabled; rendered strictly on-demand via _camera.Render())
            var camObj = new GameObject("DiceTrayCamera") { layer = DiceLayer };
            camObj.transform.SetParent(_rigRoot.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 2.30f, -1.72f);
            camObj.transform.localRotation = Quaternion.Euler(53.3f, 0f, 0f);
            _camera = camObj.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.allowHDR = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.13f, 0.075f, 0.045f, 1f);
            _camera.cullingMask = 1 << DiceLayer;
            _camera.fieldOfView = 36f;
            _camera.nearClipPlane = 0.2f;
            _camera.farClipPlane = 12f;
            _camera.targetTexture = _renderTexture;

            // Contact shadow quad on felt plane
            var shadowObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowObj.name = "DiceContactShadow";
            shadowObj.layer = DiceLayer;
            var col = shadowObj.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            shadowObj.transform.SetParent(_rigRoot.transform, false);
            shadowObj.transform.localPosition = new Vector3(0f, -0.52f, 0f);
            shadowObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _shadowDisc = shadowObj.transform;

            _shadowTex = BuildRadialShadowDisc(64);
            Shader shadowShader = Shader.Find("Sprites/Default")
                ?? Shader.Find("UI/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shadowShader != null)
            {
                _shadowMat = new Material(shadowShader)
                {
                    color = Color.white,
                    mainTexture = _shadowTex,
                    renderQueue = (int)RenderQueue.Transparent
                };
                if (_shadowMat.HasProperty("_BaseMap")) _shadowMat.SetTexture("_BaseMap", _shadowTex);
                if (_shadowMat.HasProperty("_BaseColor")) _shadowMat.SetColor("_BaseColor", Color.white);
                if (_shadowMat.HasProperty("_Surface")) _shadowMat.SetFloat("_Surface", 1f);
                if (_shadowMat.HasProperty("_ZWrite")) _shadowMat.SetFloat("_ZWrite", 0f);
                shadowObj.GetComponent<Renderer>().sharedMaterial = _shadowMat;
            }

            // Parent trajectory pivot + child symmetry-corrected Sculta die mesh
            var pivotObj = new GameObject("DiceTrajectoryPivot") { layer = DiceLayer };
            pivotObj.transform.SetParent(_rigRoot.transform, false);
            _dicePivot = pivotObj.transform;

            var dieInstance = UnityEngine.Object.Instantiate(diePrefab, _dicePivot, false);
            dieInstance.name = "VisualDiceMesh";
            SetLayerRecursively(dieInstance, DiceLayer);
            _diceMeshChild = dieInstance.transform;

            BakePipVertexColors(dieInstance);

            Shader litShader = Resources.Load<Shader>("Dice/MunchkinDiceLit")
                ?? Shader.Find("Munchkin/DiceVertexLit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            if (litShader != null)
            {
                _ivoryMat = new Material(litShader);
                var ivory = new Color(0.88f, 0.79f, 0.61f, 1f);
                _ivoryMat.color = ivory;
                if (_ivoryMat.HasProperty("_BaseColor")) _ivoryMat.SetColor("_BaseColor", ivory);
                if (_ivoryMat.HasProperty("_Smoothness")) _ivoryMat.SetFloat("_Smoothness", 0.30f);
                if (_ivoryMat.HasProperty("_KeyLightDir")) _ivoryMat.SetVector("_KeyLightDir", new Vector4(0.48f, 0.72f, -0.50f, 0f));
                if (_ivoryMat.HasProperty("_KeyLightColor")) _ivoryMat.SetColor("_KeyLightColor", new Color(0.95f, 0.87f, 0.70f, 1f));
                if (_ivoryMat.HasProperty("_AmbientColor")) _ivoryMat.SetColor("_AmbientColor", new Color(0.30f, 0.23f, 0.16f, 1f));
                if (_ivoryMat.HasProperty("_SpecStrength")) _ivoryMat.SetFloat("_SpecStrength", 0.22f);
                foreach (var r in dieInstance.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = _ivoryMat;
            }

            return true;
        }

        private void BakePipVertexColors(GameObject dieInstance)
        {
            var filter = dieInstance.GetComponentInChildren<MeshFilter>(true);
            if (filter == null || filter.sharedMesh == null) return;

            _dieVertexColoredMesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            _dieVertexColoredMesh.name = "MunchkinDie3D_VertexColored";
            Vector3[] verts = _dieVertexColoredMesh.vertices;
            var colors = new Color[verts.Length];

            var flatIvory = new Color(0.88f, 0.79f, 0.61f, 1f);
            var bevelIvory = new Color(0.74f, 0.64f, 0.46f, 0.55f);
            var pipEdge = new Color(0.74f, 0.63f, 0.45f, 0.25f);
            var pipDeep = new Color(0.10f, 0.04f, 0.03f, 0.0f);

            for (int i = 0; i < verts.Length; i++)
            {
                float ax = Mathf.Abs(verts[i].x);
                float ay = Mathf.Abs(verts[i].y);
                float az = Mathf.Abs(verts[i].z);
                float maxC = Mathf.Max(ax, Mathf.Max(ay, az));
                float minC = Mathf.Min(ax, Mathf.Min(ay, az));
                float secondC = ax + ay + az - maxC - minC;

                if (secondC < 0.42f && maxC < 0.492f)
                {
                    float depth01 = Mathf.Clamp01((0.492f - maxC) / 0.055f);
                    colors[i] = Color.Lerp(pipEdge, pipDeep, depth01);
                }
                else if (secondC >= 0.42f)
                {
                    colors[i] = bevelIvory;
                }
                else
                {
                    colors[i] = flatIvory;
                }
            }

            _dieVertexColoredMesh.colors = colors;
            filter.sharedMesh = _dieVertexColoredMesh;
        }

        public void PrepareRoll(int serverResultFace, uint visualSeed)
        {
            if (!EnsureInitialized()) return;

            _currentNaturalTop = (int)(visualSeed % 6u) + 1;
            int yawVariant = (int)((visualSeed >> 3) % 4u);
            float finalTableYaw = ((visualSeed >> 5) % 12u) * 30f - 15f;

            _bakedEndRot = Quaternion.Euler(0f, finalTableYaw, 0f) * DiceCubeSymmetry.RotationBringingFaceUp(_currentNaturalTop);
            _diceMeshChild.localRotation = DiceCubeSymmetry.ResolveMeshOffset(_currentNaturalTop, serverResultFace, yawVariant);

            float angleRad = ((visualSeed % 8u) * 45f + 22f) * Mathf.Deg2Rad;
            _tossStartOffset = new Vector3(Mathf.Cos(angleRad) * 0.44f, 0f, Mathf.Sin(angleRad) * 0.34f);
            _spinAxis = new Vector3(Mathf.Sin(angleRad), 0.45f, -Mathf.Cos(angleRad)).normalized;
        }

        public void SampleAndRender(float t01)
        {
            if (!_gpuAvailable || _camera == null || _dicePivot == null) return;

            t01 = Mathf.Clamp01(t01);
            float easeOut = 1f - Mathf.Pow(1f - t01, 2.4f);

            // 3 damped bounces across the emerald felt (height reaches 0 cleanly at t=1 and stays inside frustum)
            float envelope = (1f - t01) * (1f - t01);
            float bounceHeight = Mathf.Abs(Mathf.Sin(t01 * Mathf.PI * 3.0f)) * 0.58f * envelope;
            Vector3 planar = Vector3.Lerp(_tossStartOffset, Vector3.zero, easeOut);

            _dicePivot.localPosition = new Vector3(planar.x, bounceHeight, planar.z);

            float spinDegrees = (1f - easeOut) * 640f;
            Quaternion tumble = Quaternion.AngleAxis(spinDegrees, _spinAxis);
            _dicePivot.localRotation = tumble * _bakedEndRot;

            if (_shadowDisc != null)
            {
                float s = Mathf.Lerp(1.02f, 0.58f, Mathf.Clamp01(bounceHeight));
                _shadowDisc.localPosition = new Vector3(planar.x + 0.06f * bounceHeight, -0.51f, planar.z - 0.06f * bounceHeight);
                _shadowDisc.localScale = new Vector3(s, s, 1f);
            }

            _camera.Render();
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        private static Texture2D BuildRadialShadowDisc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "DiceRadialShadowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - r);
                    byte alpha = (byte)Mathf.RoundToInt(falloff * falloff * 184f);
                    pixels[y * size + x] = new Color32(14, 7, 3, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        public void Dispose()
        {
            if (_camera != null) _camera.targetTexture = null;
            if (_rigRoot != null)
            {
                UnityEngine.Object.Destroy(_rigRoot);
                _rigRoot = null;
            }
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                UnityEngine.Object.Destroy(_renderTexture);
                _renderTexture = null;
            }
            if (_dieVertexColoredMesh != null)
            {
                UnityEngine.Object.Destroy(_dieVertexColoredMesh);
                _dieVertexColoredMesh = null;
            }
            if (_ivoryMat != null)
            {
                UnityEngine.Object.Destroy(_ivoryMat);
                _ivoryMat = null;
            }
            if (_shadowMat != null)
            {
                UnityEngine.Object.Destroy(_shadowMat);
                _shadowMat = null;
            }
            if (_shadowTex != null)
            {
                UnityEngine.Object.Destroy(_shadowTex);
                _shadowTex = null;
            }
            _initialized = false;
        }
    }
}
