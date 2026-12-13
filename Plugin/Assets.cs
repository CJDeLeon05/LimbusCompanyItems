using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Audio;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Models, textures and sounds embedded in the DLL (made by the scripts in tools/):
    ///   *.mesh: int vertexCount, int indexCount, float3 positions, float3 normals, float2 uvs, int indices (metres, Unity axes)
    ///   *.png:  textures (a palette of flat colours for the models)
    ///   *.pcm:  mono 16-bit 24 kHz sound
    /// </summary>
    internal static class Assets
    {
        const int SoundRate = 24000;

        internal static byte[] Bytes(string name)
        {
            using (var s = typeof(Assets).Assembly.GetManifestResourceStream("LimbusCompanyItems." + name))
            {
                if (s == null) throw new FileNotFoundException("Embedded asset missing: " + name);
                var b = new byte[s.Length];
                int read = 0;
                while (read < b.Length) read += s.Read(b, read, b.Length - read);
                return b;
            }
        }

        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        internal static Mesh LoadMesh(string name)
        {
            if (meshes.TryGetValue(name, out var cached) && cached) return cached;
            var b = Has(name + ".mesh") ? Bytes(name + ".mesh") : Gunzip(Bytes(name + ".mesh.gz"));   // models are kept gzipped
            int nv = System.BitConverter.ToInt32(b, 0), ni = System.BitConverter.ToInt32(b, 4), o = 8;
            var v = new Vector3[nv]; var n = new Vector3[nv]; var uv = new Vector2[nv]; var idx = new int[ni];
            for (int i = 0; i < nv; i++, o += 12) v[i] = new Vector3(F(b, o), F(b, o + 4), F(b, o + 8));
            for (int i = 0; i < nv; i++, o += 12) n[i] = new Vector3(F(b, o), F(b, o + 4), F(b, o + 8));
            for (int i = 0; i < nv; i++, o += 8) uv[i] = new Vector2(F(b, o), F(b, o + 4));
            for (int i = 0; i < ni; i++, o += 4) idx[i] = System.BitConverter.ToInt32(b, o);
            var m = new Mesh { name = name };
            if (nv > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v; m.normals = n; m.uv = uv; m.triangles = idx;
            m.RecalculateBounds();
            return meshes[name] = m;
        }

        static byte[] Gunzip(byte[] gz)
        {
            using (var z = new System.IO.Compression.GZipStream(new MemoryStream(gz), System.IO.Compression.CompressionMode.Decompress))
            using (var o = new MemoryStream()) { z.CopyTo(o); return o.ToArray(); }
        }

        static float F(byte[] b, int o) => System.BitConverter.ToSingle(b, o);

        internal static Texture2D LoadTexture(string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            t.LoadImage(Has(name + ".png") ? Bytes(name + ".png") : Bytes(name + ".jpg"));   // big photos are kept as jpg
            return t;
        }

        /// <summary>A flat-colour palette: no mipmaps, no filtering, so colours don't bleed.</summary>
        internal static Texture2D LoadPalette(string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            t.LoadImage(Has(name + ".png") ? Bytes(name + ".png") : Bytes(name + ".jpg"));   // big photos are kept as jpg
            return t;
        }

        static readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();

        internal static AudioClip LoadSound(string name)
        {
            if (sounds.TryGetValue(name, out var c) && c) return c;
            float[] samples;
            if (Has(name + ".adpcm")) samples = Adpcm(Bytes(name + ".adpcm"));
            else
            {
                var b = Bytes(name + ".pcm");
                samples = new float[b.Length / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = System.BitConverter.ToInt16(b, i * 2) / 32768f;
            }
            c = AudioClip.Create(name, samples.Length, 1, SoundRate, false);
            c.SetData(samples, 0);
            return sounds[name] = c;
        }

        static bool Has(string name) => typeof(Assets).Assembly.GetManifestResourceInfo("LimbusCompanyItems." + name) != null;

        static readonly int[] AdpcmSteps = {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
            107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428,
            4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350,
            22385, 24623, 27086, 29794, 32767 };
        static readonly int[] AdpcmIndex = { -1, -1, -1, -1, 2, 4, 6, 8 };

        /// <summary>IMA ADPCM, as tools/pcm_to_adpcm.py writes it: a sample count, then two 4-bit codes a byte.</summary>
        static float[] Adpcm(byte[] b)
        {
            int n = System.BitConverter.ToInt32(b, 0);
            var samples = new float[n];
            int pred = 0, idx = 0;
            for (int i = 0; i < n; i++)
            {
                int code = (b[4 + (i >> 1)] >> ((i & 1) * 4)) & 15;
                int step = AdpcmSteps[idx];
                int delta = step >> 3;
                if ((code & 4) != 0) delta += step;
                if ((code & 2) != 0) delta += step >> 1;
                if ((code & 1) != 0) delta += step >> 2;
                pred = Mathf.Clamp((code & 8) != 0 ? pred - delta : pred + delta, -32768, 32767);
                idx = Mathf.Clamp(idx + AdpcmIndex[code & 7], 0, 88);
                samples[i] = pred / 32768f;
            }
            return samples;
        }

        static AudioSource Source(string label, AudioClip clip, Transform parent, float volume, float maxDistance)
        {
            var go = new GameObject("LimbusCompanyItems " + label + " " + (clip ? clip.name : "?"));
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.outputAudioMixerGroup = Mixer;
            return src;
        }

        /// <summary>One-shot 3D sound following a transform, on the game's sound-effects mixer.</summary>
        internal static void Play(AudioClip clip, Transform follow, float volume = 1f, float maxDistance = 15f)
        {
            if (!clip) return;
            var src = Source("Sound", clip, follow, volume, maxDistance);
            src.Play();
            Object.Destroy(src.gameObject, clip.length + 0.2f);
        }

        /// <summary>A looping 3D sound on a transform.</summary>
        internal static AudioSource Loop(AudioClip clip, Transform follow, float volume = 1f, float maxDistance = 15f)
        {
            var src = Source("Loop", clip, follow, volume, maxDistance);
            src.loop = true;
            if (clip) { src.time = Random.Range(0f, clip.length); src.Play(); }
            return src;
        }

        static AudioMixerGroup mixer;
        internal static AudioMixerGroup Mixer
        {
            get
            {
                if (mixer || !AudioManager.instance || !AudioManager.instance.SoundMasterGroup) return mixer;
                var groups = AudioManager.instance.SoundMasterGroup.audioMixer.FindMatchingGroups("Sound Effects");
                mixer = groups.Length > 0 ? groups[0] : AudioManager.instance.SoundMasterGroup;
                return mixer;
            }
        }

        /// <summary>A copy of a REPO material showing our palette: matte, no metal, no glow.</summary>
        internal static Material MakeMaterial(Material baseMat, string name, Texture2D albedo, float smoothness = 0.15f)
        {
            var mat = baseMat ? new Material(baseMat) : new Material(Shader.Find("Standard"));
            mat.name = name;
            foreach (var p in new[] { "_BaseTexture", "_MainTex", "_BaseMap", "_AlbedoTexture" })
                if (mat.HasProperty(p)) mat.SetTexture(p, albedo);
            foreach (var p in new[] { "_NormalTexture", "_BumpMap" })
                if (mat.HasProperty(p)) mat.SetTexture(p, null);
            foreach (var p in new[] { "_BaseColor", "_Color", "_AlbedoColor" })
                if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            foreach (var p in new[] { "_MetallicTexture", "_SmoothnessTexture", "_MetallicGlossMap", "_SpecGlossMap" })
                if (mat.HasProperty(p)) mat.SetTexture(p, null);
            mat.DisableKeyword("_METALLICGLOSSMAP"); mat.DisableKeyword("_SPECGLOSSMAP"); mat.DisableKeyword("_NORMALMAP");
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
            if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            foreach (var p in new[] { "_Smoothness", "_Glossiness" })
                if (mat.HasProperty(p)) mat.SetFloat(p, smoothness);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            if (mat.HasProperty("_EmissionTexture")) mat.SetTexture("_EmissionTexture", null);
            // REPO materials ship with a UV offset of 1 (see the Zap Gun).
            if (mat.HasProperty("_TilingX")) { mat.SetFloat("_TilingX", 1f); mat.SetFloat("_TilingY", 1f); }
            if (mat.HasProperty("_OffsetX")) { mat.SetFloat("_OffsetX", 0f); mat.SetFloat("_OffsetY", 0f); }
            return mat;
        }
    }
}
