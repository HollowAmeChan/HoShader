using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.PostProcessing
{
    internal sealed class HoPostMaterials : IDisposable
    {
        private readonly List<Material> slots = new();
        private readonly HashSet<string> warnings = new();

        public Material Resolve(HoPostLayer layer, HoPostEffectInfo effect, HoPostSettings settings, int index)
        {
            bool preview = effect.Stage == HoPostStage.BeforeTransparents;
            Material source = preview ? null : layer.materialOverride;
            Shader shader = preview ? Shader.Find(SceneShaderIDs.DefaultLayerShaderName)
                : source != null ? source.shader : layer.shaderOverride;
            if (shader == null)
            {
                if (layer.effect == HoPostEffect.CustomMaterial) shader = settings.defaultLayerShader;
                else if (layer.effect == HoPostEffect.SurfaceMaterial) shader = settings.defaultSurfaceShader;
                if (shader == null && layer.effect is HoPostEffect.CustomMaterial or HoPostEffect.SurfaceMaterial)
                {
                    Warn(layer, "没有指定材质或着色器");
                    return null;
                }
                if (shader == null) shader = Shader.Find(effect.ShaderName);
            }
            if (shader == null || !shader.isSupported || !preview && (layer.passIndex < 0 || layer.passIndex >= shader.passCount))
            {
                Warn(layer, "着色器不可用或通道编号无效");
                return null;
            }

            // Recorded draws keep their material until the graph executes. A separate
            // instance per draw also prevents writes to a user's source material.
            while (index >= slots.Count) slots.Add(null);
            Material result = slots[index];
            if (result == null || result.shader != shader)
            {
                CoreUtils.Destroy(result);
                slots[index] = result = CoreUtils.CreateEngineMaterial(shader);
            }
            if (source != null) result.CopyPropertiesFromMaterial(source);
            if (effect.Mask == HoPostMask.Coverage && source == null && layer.shaderOverride == null)
                CoreUtils.SetKeyword(result, "HO_POST_REGION", layer.NeedsMask);
            if (layer.effect == HoPostEffect.Glow && source == null && layer.shaderOverride == null)
                CoreUtils.SetKeyword(result, "HO_POST_STAR_PROFILE", Mathf.RoundToInt(layer.parameters0.w) == 2 && layer.parameters3.x > .5f);
            if (layer.effect == HoPostEffect.DepthOfField && source == null && layer.shaderOverride == null)
                CoreUtils.SetKeyword(result, "HO_POST_FOCUS_BAND", layer.parameters0.x >= .5f && layer.parameters6.x > .5f);
            return result;
        }

        private void Warn(HoPostLayer layer, string reason)
        {
            string detail = $"Ho 后处理已跳过「{layer.name}」({layer.effect})，{reason}。";
            if (warnings.Add(detail)) Debug.LogWarning(detail);
        }

        public void Trim(int count)
        {
            for (int i = slots.Count - 1; i >= count; --i)
            {
                CoreUtils.Destroy(slots[i]);
                slots.RemoveAt(i);
            }
        }

        public void Dispose()
        {
            Trim(0);
            warnings.Clear();
        }
    }
}
