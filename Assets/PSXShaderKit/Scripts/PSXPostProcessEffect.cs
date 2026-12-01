using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PSXShaderKit
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public class PSXPostProcessEffect : MonoBehaviour
    {
        public enum ColorEmulationMode
        {
            Off = 0,
            Fullscreen_Customizable = 1,
            Fullscreen_Accurate = 2,
            PerObject_Accurate = 3
        };

        public enum DitheringMatrixSize
        {
            Dither2x2 = 0,
            Dither4x4 = 1,
            Dither4x4_PS1Pattern = 2
        }

        public enum ResolutionMode
        {
            Preset = 0,
            DownscaleFactor = 1,
            Custom = 2
        }

        public enum ResolutionPreset
        {
            Res320x240 = 0, // PlayStation 1 standard (NTSC 320x240)
            Res256x224 = 1, // Retro low-res (256x224)
            Res640x480 = 2, // PlayStation 1 high-res (menus/racing)
            Res512x240 = 3  // PlayStation 1 wide
        }

        [Header("Resolution & Pixelation")]
        [SerializeField]
        [Tooltip("How the target retro resolution is determined.")]
        private ResolutionMode _ResolutionMode = ResolutionMode.Preset;

        [SerializeField]
        [Tooltip("Standard retro console resolution preset.")]
        private ResolutionPreset _ResolutionPreset = ResolutionPreset.Res320x240;

        [SerializeField]
        [Tooltip("Arbitrary custom pixel resolution.")]
        private Vector2 _CustomResolution = new Vector2(320, 240);

        [SerializeField]
        [Range(0.01f, 1.0f)]
        [Tooltip("Scale factor when using DownscaleFactor mode (0.25 = 1/4th native resolution).")]
        private float _PixelationFactor = 0.25f;

        [Header("Color & Dithering")]
        [SerializeField]
        [Tooltip("Color emulation mode: Fullscreen_Accurate simulates 15-bit PS1 color depth with authentic 4x4 Bayer matrix dithering.")]
        private ColorEmulationMode _ColorEmulationMode = ColorEmulationMode.Fullscreen_Accurate;

        [SerializeField]
        [Tooltip("The color depth per channel for Fullscreen_Customizable mode.")]
        private Vector3 _FullscreenColorDepth = new Vector3(256, 256, 256);

        [SerializeField]
        [Tooltip("The dither depth for Fullscreen_Customizable mode.")]
        private Vector3 _FullscreenDitherDepth = new Vector3(32, 32, 32);

        [SerializeField]
        [Tooltip("The dithering matrix to use.")]
        private DitheringMatrixSize _DitheringMatrixSize = DitheringMatrixSize.Dither4x4_PS1Pattern;

        [SerializeField]
        [Range(0.01f, 4.0f)]
        [Tooltip("Scales the dithering matrix pattern relative to pixels.")]
        private float _DitheringScale = 1.0f;

        [Header("CRT Interlacing / Scanlines")]
        [SerializeField]
        [Tooltip("Thickness in pixel rows of scanlines/interlacing. 0 disables interlacing.")]
        private int _InterlacingSize = 1;

        [SerializeField]
        [Range(0.0f, 1.0f)]
        [Tooltip("Intensity / darkness of the interlacing scanlines.")]
        private float _InterlacingDarkness = 0.35f;

        [Header("Shaders (Auto-loaded if empty)")]
        [SerializeField]
        private Shader _UrpPostProcessShader;
        [SerializeField]
        private Shader _PostProcessShader;
        [SerializeField]
        private Shader _PostProcessShaderAccurate;
        [SerializeField]
        private Shader _PixelationShader;
        [SerializeField]
        private Shader _InterlacingShader;

        private Material _UrpPostProcessMaterial;
        private Material _PostProcessMaterial;
        private Material _PostProcessMaterialAccurate;
        private Material _PixelationMaterial;
        private Material _InterlacingMaterial;
        private RenderTexture _PreviousFrame;

        void OnEnable()
        {
            InitMaterials();
            UpdateValues();
        }

        void Start()
        {
            InitMaterials();
            UpdateValues();
        }

        void OnValidate()
        {
            UpdateValues();
        }

        void OnDisable()
        {
            if (_PreviousFrame != null)
            {
                RenderTexture.ReleaseTemporary(_PreviousFrame);
                _PreviousFrame = null;
            }
        }

        private void InitMaterials()
        {
            if (_UrpPostProcessShader == null)
                _UrpPostProcessShader = Shader.Find("Hidden/PSX-PostProcess-URP");

            if (_PostProcessShader == null)
                _PostProcessShader = Shader.Find("Hidden/PSX-PostProcess");

            if (_PostProcessShaderAccurate == null)
                _PostProcessShaderAccurate = Shader.Find("Hidden/PSX-PostProcess-Accurate");

            if (_PixelationShader == null)
                _PixelationShader = Shader.Find("Hidden/PSX-Pixelation");

            if (_InterlacingShader == null)
                _InterlacingShader = Shader.Find("Hidden/PSX-Interlacing");

            if (_UrpPostProcessShader != null && _UrpPostProcessMaterial == null)
                _UrpPostProcessMaterial = new Material(_UrpPostProcessShader);

            if (_PostProcessShader != null && _PostProcessMaterial == null)
                _PostProcessMaterial = new Material(_PostProcessShader);

            if (_PostProcessShaderAccurate != null && _PostProcessMaterialAccurate == null)
                _PostProcessMaterialAccurate = new Material(_PostProcessShaderAccurate);

            if (_PixelationShader != null && _PixelationMaterial == null)
                _PixelationMaterial = new Material(_PixelationShader);

            if (_InterlacingShader != null && _InterlacingMaterial == null)
                _InterlacingMaterial = new Material(_InterlacingShader);
        }

        public void UpdateValues()
        {
            Shader.SetGlobalFloat("_PSX_ObjectDithering", _ColorEmulationMode == ColorEmulationMode.PerObject_Accurate ? 1 : 0);
        }

        public Vector2 GetTargetResolution(int screenWidth, int screenHeight)
        {
            switch (_ResolutionMode)
            {
                case ResolutionMode.Preset:
                    switch (_ResolutionPreset)
                    {
                        case ResolutionPreset.Res256x224:
                            return new Vector2(256, 224);
                        case ResolutionPreset.Res640x480:
                            return new Vector2(640, 480);
                        case ResolutionPreset.Res512x240:
                            return new Vector2(512, 240);
                        case ResolutionPreset.Res320x240:
                        default:
                            return new Vector2(320, 240);
                    }

                case ResolutionMode.Custom:
                    return new Vector2(Mathf.Max(32, _CustomResolution.x), Mathf.Max(32, _CustomResolution.y));

                case ResolutionMode.DownscaleFactor:
                default:
                    float factor = Mathf.Clamp(_PixelationFactor, 0.01f, 1.0f);
                    return new Vector2(Mathf.Max(32, screenWidth * factor), Mathf.Max(32, screenHeight * factor));
            }
        }

        public void UpdateMaterialProperties(Material material, MaterialPropertyBlock propertyBlock)
        {
            int screenW = Screen.width > 0 ? Screen.width : 1920;
            int screenH = Screen.height > 0 ? Screen.height : 1080;
            Vector2 targetRes = GetTargetResolution(screenW, screenH);

            propertyBlock.SetVector("_TargetResolution", new Vector4(targetRes.x, targetRes.y, 0, 0));
            propertyBlock.SetFloat("_PixelationFactor", _PixelationFactor);
            propertyBlock.SetInt("_ColorEmulationMode", (int)_ColorEmulationMode);
            propertyBlock.SetVector("_ColorResolution", new Vector4(_FullscreenColorDepth.x, _FullscreenColorDepth.y, _FullscreenColorDepth.z, 0));
            propertyBlock.SetVector("_DitherResolution", new Vector4(_FullscreenDitherDepth.x, _FullscreenDitherDepth.y, _FullscreenDitherDepth.z, 0));

            float matrixValue = 1.0f;
            if (_DitheringMatrixSize == DitheringMatrixSize.Dither2x2) matrixValue = 0.0f;
            else if (_DitheringMatrixSize == DitheringMatrixSize.Dither4x4) matrixValue = 0.5f;
            else if (_DitheringMatrixSize == DitheringMatrixSize.Dither4x4_PS1Pattern) matrixValue = 1.0f;

            propertyBlock.SetFloat("_HighResDitherMatrix", matrixValue);
            propertyBlock.SetFloat("_DitheringScale", _DitheringScale);
            propertyBlock.SetFloat("_InterlacingEnabled", _InterlacingSize > 0 ? 1.0f : 0.0f);
            propertyBlock.SetInt("_InterlacingSize", Mathf.Max(1, _InterlacingSize));
            propertyBlock.SetFloat("_InterlacedFrameIndex", Time.frameCount % 2);
            propertyBlock.SetFloat("_InterlacingDarkness", _InterlacingDarkness);
        }

        // Fallback for Built-in Render Pipeline
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (_UrpPostProcessMaterial != null)
            {
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                UpdateMaterialProperties(_UrpPostProcessMaterial, block);
                // In built-in blit, set uniforms directly
                Vector2 targetRes = GetTargetResolution(source.width, source.height);
                _UrpPostProcessMaterial.SetVector("_TargetResolution", new Vector4(targetRes.x, targetRes.y, 0, 0));
                _UrpPostProcessMaterial.SetFloat("_PixelationFactor", _PixelationFactor);
                _UrpPostProcessMaterial.SetInt("_ColorEmulationMode", (int)_ColorEmulationMode);
                _UrpPostProcessMaterial.SetVector("_ColorResolution", _FullscreenColorDepth);
                _UrpPostProcessMaterial.SetVector("_DitherResolution", _FullscreenDitherDepth);
                _UrpPostProcessMaterial.SetFloat("_HighResDitherMatrix", _DitheringMatrixSize == DitheringMatrixSize.Dither2x2 ? 0 : (_DitheringMatrixSize == DitheringMatrixSize.Dither4x4 ? 0.5f : 1.0f));
                _UrpPostProcessMaterial.SetFloat("_DitheringScale", _DitheringScale);
                _UrpPostProcessMaterial.SetFloat("_InterlacingEnabled", _InterlacingSize > 0 ? 1.0f : 0.0f);
                _UrpPostProcessMaterial.SetInt("_InterlacingSize", Mathf.Max(1, _InterlacingSize));
                _UrpPostProcessMaterial.SetFloat("_InterlacedFrameIndex", Time.frameCount % 2);
                _UrpPostProcessMaterial.SetFloat("_InterlacingDarkness", _InterlacingDarkness);

                Graphics.Blit(source, destination, _UrpPostProcessMaterial);
                return;
            }

            // Legacy multi-pass fallback
            Graphics.Blit(source, destination);
        }
    }
}
