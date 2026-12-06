#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using OceanSecrets.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Step 21: the Neptune exterior from Blender (ResearchStation_Neptune.fbx): domes, tunnels, pipes, details.
    /// Imports it with the project's own materials, places it exactly where the old exterior stands (same parent and transform),
    /// adds colliders, lights, bubbles from the vent pipes. Safe to run again.
    /// </summary>
    public static class ArtStep21Station
    {
        const string FbxPath = "Assets/OceanSecrets/Models/ResearchStation/ResearchStation_Neptune.fbx";
        const string Root = "Station_Neptune";

        [MenuItem("OceanSecrets/Art/Step 21 - Neptune station exterior")]
        public static void Apply() { Debug.Log(Run()); }

        static Material Load(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        static Material GlassDome()
        {
            string path = "Assets/OceanSecrets/Materials/Station/MAT_GlassDome.mat";
            var m = Load(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(0.5f, 0.9f, 1f, 0.15f));
            m.SetFloat("_Smoothness", 0.95f); m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0f, 1f, 0.78f) * 0.3f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep21] stop Play mode first";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null) AssetDatabase.ImportAsset(FbxPath);

            // ---- import settings + material remap to the project's materials
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer == null) return "[ArtStep21] FBX not found: " + FbxPath;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.External;
            importer.importCameras = false; importer.importLights = false;
            var map = new Dictionary<string, Material>
            {
                { "MAT_HullMetal", Load("Assets/OceanSecrets/Materials/PBR/Hull_Grey.mat") },
                { "MAT_GlassDome", GlassDome() },
                { "MAT_RustLower", Load("Assets/OceanSecrets/Materials/Rusted_Metal.mat") },
                { "MAT_Pipes", Load("Assets/OceanSecrets/Materials/Dark_Steel.mat") },
                { "MAT_WarningStripe", Load("Assets/OceanSecrets/Materials/Hazard_Yellow_Black.mat") },
                { "MAT_WindowGlass", Load("Assets/OceanSecrets/Materials/Reinforced_Glass.mat") },
                { "MAT_Lights", Load("Assets/OceanSecrets/Materials/Emissive_Cyan_Light.mat") },
                { "MAT_EntryRamp", Load("Assets/OceanSecrets/Materials/Industrial_Concrete.mat") },
                { "MAT_Coral", Load("Assets/OceanSecrets/Materials/Station/MAT_Coral.mat") },
            };
            foreach (var kv in map)
            {
                if (kv.Value == null) return "[ArtStep21] material missing for " + kv.Key;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();

            // ---- scene
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            foreach (var old in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name == Root).Select(t => t.gameObject).ToList())
                Object.DestroyImmediate(old);

            var pillar = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Pillar_Support_01");
            if (pillar == null) return "[ArtStep21] old exterior (Pillar_Support_01) not found in scene";
            var oldRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(pillar.gameObject);
            Transform reference = oldRoot != null ? oldRoot.transform : pillar.parent;

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            inst.name = Root;
            inst.transform.SetParent(reference.parent, false);
            inst.transform.localPosition = reference.localPosition;
            inst.transform.localRotation = reference.localRotation;
            inst.transform.localScale = reference.localScale;

            // ---- per part settings
            var parts = inst.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name, r => r);
            string[] noShadow = { "Station_Pipes", "Station_Barnacles", "Station_Windows", "Station_DomeInterior", "Station_NameText", "Station_BubbleVents", "Station_Details" };
            foreach (var n in noShadow) if (parts.TryGetValue(n, out var r)) r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var n in new[] { "Station_GlassDome" }) { }
            foreach (var r in parts.Values.Where(r => r.name.StartsWith("Station_DomeSmall") || r.name == "Station_DomeLarge")) r.shadowCastingMode = ShadowCastingMode.Off;
            string[] solid = { "Station_Tower", "Station_TunnelLeft", "Station_TunnelRight", "Station_Legs", "Station_Entrance", "Station_DomeLarge", "Station_DomeSmall_L", "Station_DomeSmall_R", "Station_DomeSmall_Back", "Station_DomeSmall_Front" };
            foreach (var n in solid) if (parts.TryGetValue(n, out var r) && r.GetComponent<MeshCollider>() == null) r.gameObject.AddComponent<MeshCollider>();
            foreach (var n in new[] { "Station_Tower", "Station_TunnelLeft", "Station_TunnelRight", "Station_Legs", "Station_Entrance" })
                if (parts.TryGetValue(n, out var r)) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);

            // ---- lights
            var lightsRoot = new GameObject("Lights").transform; lightsRoot.SetParent(inst.transform, false);
            int lights = 0;
            foreach (var r in parts.Values.Where(r => r.name == "Station_DomeLarge" || r.name.StartsWith("Station_DomeSmall")))
            {
                var go = new GameObject("DomeGlow_" + r.name); go.transform.SetParent(lightsRoot, false);
                go.transform.position = r.bounds.center;
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0f, 0.78f, 0.7f); l.intensity = 1.5f; l.range = 8f; l.shadows = LightShadows.None;
                lights++;
            }
            if (parts.TryGetValue("Station_Entrance", out var ent))
            {
                var b = ent.bounds;
                bool alongX = b.size.x > b.size.z;
                for (int s = -1; s <= 1; s += 2)
                {
                    var go = new GameObject("EntrySpot_" + (s < 0 ? "A" : "B")); go.transform.SetParent(lightsRoot, false);
                    Vector3 offset = alongX ? new Vector3(s * b.extents.x * 0.8f, 0f, 0f) : new Vector3(0f, 0f, s * b.extents.z * 0.8f);
                    go.transform.position = new Vector3(b.center.x, b.max.y - 0.3f, b.center.z) + offset;
                    go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    var l = go.AddComponent<Light>(); l.type = LightType.Spot; l.color = new Color(1f, 0.94f, 0.78f); l.intensity = 2f; l.range = 10f; l.spotAngle = 45f; l.shadows = LightShadows.None;
                    lights++;
                }
            }
            int warn = 0;
            foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("WarningLight_Red_0") && t.name.CompareTo("WarningLight_Red_05") < 0).ToList())
            {
                var go = new GameObject("WarnLight_" + t.name); go.transform.SetParent(lightsRoot, false);
                go.transform.position = t.position + Vector3.up * 0.3f;
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.2f, 0f); l.intensity = 0.8f; l.range = 3f; l.shadows = LightShadows.None;
                var w = go.AddComponent<StationWarningLight>(); w.phase = warn * 0.37f; w.onIntensity = 1.5f;
                warn++; lights++;
            }
            inst.AddComponent<StationLightLOD>();

            // ---- bubbles from the four vent pipe ends
            int bubbles = 0;
            if (parts.TryGetValue("Station_BubbleVents", out var vents))
            {
                var mesh = vents.GetComponent<MeshFilter>().sharedMesh;
                var tr = vents.transform;
                // the four vent tops = the four highest clusters of vertices (up axis = world up)
                var verts = mesh.vertices.Select(v => tr.TransformPoint(v)).OrderByDescending(p => p.y).ToList();
                var tops = new List<Vector3>();
                foreach (var p in verts) { if (tops.All(t => (new Vector2(t.x, t.z) - new Vector2(p.x, p.z)).sqrMagnitude > 1f)) tops.Add(p); if (tops.Count == 4) break; }
                var bubbleMat = Load("Assets/OceanSecrets/Materials/PBR/Bubble.mat");
                foreach (var top in tops)
                {
                    var go = new GameObject("VentBubbles"); go.transform.SetParent(inst.transform, false);
                    go.transform.position = top + Vector3.up * 0.1f; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    var ps = go.AddComponent<ParticleSystem>();
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = ps.main; main.loop = true; main.playOnAwake = true; main.startLifetime = 4f; main.startSpeed = 0.3f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.15f); main.maxParticles = 40; main.simulationSpace = ParticleSystemSimulationSpace.World;
                    main.startColor = new Color(1f, 1f, 1f, 0.7f);
                    var em = ps.emission; em.rateOverTime = 5f;
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.1f;
                    var col = ps.colorOverLifetime; col.enabled = true;
                    var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.15f), new GradientAlphaKey(0f, 1f) });
                    col.color = grad;
                    var rend = go.GetComponent<ParticleSystemRenderer>(); if (bubbleMat != null) rend.sharedMaterial = bubbleMat;
                    ps.Play();
                    bubbles++;
                }
            }

            // ---- sanity: the new tower must sit on the old control module (same axes as the old exterior)
            string check = "";
            var module = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Roof_ControlModule");
            if (module != null && parts.TryGetValue("Station_Tower", out var tower))
            {
                var mr = module.GetComponent<Renderer>();
                if (mr != null) check = " towerOffsetFromModule(xz)=" + new Vector2(tower.bounds.center.x - mr.bounds.center.x, tower.bounds.center.z - mr.bounds.center.z).magnitude.ToString("F2");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "[ArtStep21] Neptune placed under " + (reference.parent != null ? reference.parent.name : "scene root") + ", parts " + parts.Count + ", lights " + lights + ", bubbles " + bubbles + check;
        }
    }
}
#endif
