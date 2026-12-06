#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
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
    /// Art step 14, polish: the flat hard-edged sand paths, silt patches and mounds get the seabed's own sand with a
    /// soft ragged border, and the diver kicks up sand near the floor. Safe to run again.
    /// </summary>
    public static class ArtStep14Polish
    {
        const string MeshFolder = "Assets/OceanSecrets/Models/SeabedBlend";
        const string Suffix = "_Blend";

        [MenuItem("OceanSecrets/Art/Step 14 - Polish (seabed blend, sand puffs)")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep14] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep14] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            var terrain = all.FirstOrDefault(r => r.name == "Terrain_Ocean");
            var seabed = AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/PBR/Seabed_PBR.mat");
            if (terrain == null || seabed == null) return "[ArtStep14] seabed not found, run art step 1 first";

            var path = Overlay("Seabed_Path", seabed, 1.13f, 0.14f, 0.85f);
            var silt = Overlay("Seabed_Silt", seabed, 0.8f, 0.72f, 0.9f);
            var wreckSilt = Overlay("Seabed_WreckSilt", seabed, 0.68f, 0.58f, 0.95f);

            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/OceanSecrets/Models", "SeabedBlend");

            // the visible seabed itself, to measure how far a mound sticks out of it
            var probe = new GameObject("temp_seabed") { hideFlags = HideFlags.HideAndDontSave };
            probe.transform.SetPositionAndRotation(terrain.transform.position, terrain.transform.rotation);
            probe.transform.localScale = terrain.transform.lossyScale;
            var floor = probe.AddComponent<MeshCollider>();
            floor.sharedMesh = terrain.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();

            var report = new List<string>();
            int done = 0;
            foreach (var renderer in all)
            {
                string group = renderer.transform.parent != null ? renderer.transform.parent.name : "";
                string name = renderer.name;
                Material material = null;
                bool mound = name.StartsWith("SedimentMound");
                if (group == "Seabed_SandAndPaths") material = name.Contains("Path") ? path : name.StartsWith("SedimentPatch") ? silt : null;
                else if (group == "Reef_RocksAndDecor") material = name.StartsWith("SandPath") || name.StartsWith("SandPlaza") ? path : mound ? silt : null;
                else if (group == "Shipwreck_Debris") material = mound ? wreckSilt : null;
                if (material == null) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;

                var source = filter.sharedMesh;
                var vertices = source.vertices;
                var rim = RimVertices(source);
                int inside = rim.Count(r => !r);
                // an open sheet fades from its rim; a closed lump (or a sheet with no inner points) by its height over the seabed
                bool byRim = !mound && rim.Any(r => r) && inside > vertices.Length / 5;
                var colours = new Color[vertices.Length];
                int visible = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    float alpha;
                    if (byRim) alpha = rim[i] ? 0f : 1f;
                    else
                    {
                        Vector3 world = filter.transform.TransformPoint(vertices[i]);
                        float over = floor.Raycast(new Ray(world + Vector3.up * 20f, Vector3.down), out var hit, 60f) ? world.y - hit.point.y : 0f;
                        alpha = Mathf.Clamp01((over - 0.04f) / 0.55f);
                    }
                    if (alpha > 0.5f) visible++;
                    colours[i] = new Color(1f, 1f, 1f, alpha);
                }

                var mesh = source;
                if (!AssetDatabase.GetAssetPath(source).StartsWith(MeshFolder))
                {
                    string file = MeshFolder + "/" + name + Suffix + ".asset";
                    var copy = Object.Instantiate(source);
                    copy.name = name + Suffix;
                    mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
                    if (mesh == null) { AssetDatabase.CreateAsset(copy, file); mesh = copy; }
                    else { EditorUtility.CopySerialized(copy, mesh); Object.DestroyImmediate(copy); }
                }
                mesh.colors = colours;
                EditorUtility.SetDirty(mesh);

                filter.sharedMesh = mesh;
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                report.Add(name + (byRim ? " rim " : " height ") + visible + "/" + vertices.Length);
                done++;
            }
            Object.DestroyImmediate(probe);
            Physics.SyncTransforms();

            // the loose rocks were glossy enough to read as pools of water: matte, textured stone instead
            var dark = Rock("Rock_Matte_Dark", new Color(1.25f, 1.25f, 1.22f));
            var grey = Rock("Rock_Matte_Grey", new Color(1.6f, 1.58f, 1.52f));
            int rocks = 0;
            foreach (var renderer in all.Where(r => r.transform.parent != null && r.transform.parent.name == "Rocks_Natural"))
            {
                var materials = renderer.sharedMaterials;
                bool dirty = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    var swap = materials[i].name == "Rock_DarkWet" ? dark : materials[i].name == "Stone_BlueGrey" ? grey : null;
                    if (swap == null) continue;
                    materials[i] = swap; dirty = true; rocks++;
                }
                if (!dirty) continue;
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            var puff = ArtStep1Textures.MaterialAt("SandPuff", "OceanSecrets/SandPuff");
            puff.SetColor("_Color", new Color(0.72f, 0.76f, 0.64f));
            var holder = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "OceanSecrets_SandPuff");
            if (holder == null) { holder = new GameObject("OceanSecrets_SandPuff"); SceneManager.MoveGameObjectToScene(holder, scene); }
            var puffs = holder.GetComponent<SandPuff>();
            if (puffs == null) puffs = holder.AddComponent<SandPuff>();
            puffs.material = puff;
            EditorUtility.SetDirty(puffs);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = ShaderUtil.ShaderHasError(seabed.shader) || ShaderUtil.ShaderHasError(puff.shader);
            return "[ArtStep14] blended=" + done + " rockSlots=" + rocks + " shaderError=" + error + "\n" + string.Join("\n", report);
        }

        static Material Rock(string name, Color tint)
        {
            var m = ArtStep1Textures.MaterialAt(name, "OceanSecrets/Reef");
            var texture = ArtStep1Textures.Configure("Assets/OceanSecrets/Textures/Reef_Rock_BaseColor.png", false, false);
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_Tint", tint);
            m.SetColor("_TipColor", tint);
            m.SetColor("_GlowColor", Color.black);
            m.SetFloat("_Tile", 2.2f);
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Pattern", 0f);
            m.SetFloat("_SwayAmount", 0f);
            m.SetFloat("_Translucency", 0f);
            m.SetFloat("_SelfLight", 0.1f);
            return m;
        }

        static Material Overlay(string name, Material seabed, float brightness, float pebbles, float opacity)
        {
            var m = ArtStep1Textures.MaterialAt(name, "OceanSecrets/Seabed");
            m.CopyPropertiesFromMaterial(seabed);
            var tint = seabed.GetColor("_SandTint") * brightness; tint.a = 1f;
            var stones = seabed.GetColor("_PebbleTint") * brightness; stones.a = 1f;
            m.SetColor("_SandTint", tint);
            m.SetColor("_PebbleTint", stones);
            m.SetTexture("_RockMap", seabed.GetTexture("_SandMap"));       // the sides of a mound are sand too
            m.SetColor("_RockTint", tint);
            m.SetFloat("_PatchAmount", pebbles);
            m.SetFloat("_ParallaxDepth", 0f);
            m.SetFloat("_Overlay", 1f);
            m.SetFloat("_OverlayOpacity", opacity);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_Offset", -1f);
            m.renderQueue = 2450;                       // after the seabed and everything solid
            m.enableInstancing = true;
            return m;
        }

        /// <summary>For every vertex: does it lie on an open edge of the mesh? Vertices at the same place count as one.</summary>
        static bool[] RimVertices(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var ids = new Dictionary<Vector3Int, int>();
            var welded = vertices.Select(v =>
            {
                var key = Vector3Int.RoundToInt(v * 1000f);
                if (!ids.TryGetValue(key, out int id)) ids[key] = id = ids.Count;
                return id;
            }).ToArray();
            var edges = new Dictionary<long, int>();
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = welded[triangles[i + e]], b = welded[triangles[i + (e + 1) % 3]];
                if (a == b) continue;
                long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                edges.TryGetValue(key, out int n); edges[key] = n + 1;
            }
            var open = new HashSet<int>();
            foreach (var e in edges.Where(e => e.Value == 1)) { open.Add((int)(e.Key >> 32)); open.Add((int)(e.Key & 0xffffffff)); }
            return welded.Select(open.Contains).ToArray();
        }
    }
}
#endif
