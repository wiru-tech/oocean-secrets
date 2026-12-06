#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Art step 2: station interior (everything except the airlock and vestibule, which are step 4). One material per
    /// floor, because edge dirt, stains and screen reflections depend on the room, plus two wall panel materials.
    /// Uses Textures/PBR/DiamondPlate008C (floors) and Metal032 (walls) when present, otherwise textures already in the
    /// project. Safe to run again.
    /// </summary>
    public static class ArtStep2Interior
    {
        internal const string Tread = "DiamondPlate008C", Panel = "Metal032", Plates = "MetalPlates006";

        [MenuItem("OceanSecrets/Art/Step 2 - Station interior")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep2] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep2] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var interior = all.FirstOrDefault(t => t.name == "Station_Interior");
            var exterior = all.FirstOrDefault(t => t.name == "Station_Exterior");
            if (interior == null || exterior == null) return "[ArtStep2] station not found in " + scene.path;

            int changed = 0;
            var created = new List<Material>();

            // ---- floors
            foreach (string room in new[] { "Lab", "Control", "Generator", "Oxygen", "Hub", "DivePrep", "Storage", "Electrical" })
            {
                var floor = interior.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Floor_" + room);
                if (floor == null) continue;
                var b = floor.bounds;
                var material = Surface("Interior_Floor_" + room, Tread, "Dark_Steel_BaseColor", 1.5f);
                material.SetVector("_RoomRect", new Vector4(b.min.x, b.min.z, b.max.x, b.max.z));
                material.SetFloat("_FloorY", b.max.y);
                bool own = ArtStep1Textures.Find(Tread, "Color") == null;       // project texture is already dark
                if (room == "Control")
                {
                    Wear(material, own ? new Color(0.75f, 0.82f, 0.92f) : new Color(0.5f, 0.54f, 0.6f), 0.25f, 0.58f, 0.25f, 0.6f);
                    material.SetFloat("_ScreenGlow", 0.9f);
                    var screens = new[] { "WallScreen_Control_01", "WallScreen_Control_02", "WallScreen_Control_03" };
                    for (int i = 0; i < screens.Length; i++)
                    {
                        var screen = all.FirstOrDefault(t => t.name == screens[i]);
                        if (screen == null) continue;
                        var s = screen.GetComponent<Renderer>().bounds;
                        material.SetVector("_Screen" + i, new Vector4(s.center.x, s.center.y, s.min.z, s.extents.x * 0.92f));
                    }
                }
                else if (room == "Generator")
                {
                    Wear(material, own ? new Color(2.4f, 2.2f, 1.95f) : new Color(1.6f, 1.5f, 1.36f), 0.25f, 0.45f, 0.35f, 0.85f);
                    material.SetFloat("_OilAmount", 0.6f);
                    material.SetFloat("_HeatAmount", 0.9f);
                    material.SetVector("_Heat0", Source(all, "Support_Frame_Generator", 4.2f));
                    material.SetVector("_Heat1", Source(all, "CoolingUnit_Gen_01", 2.4f));
                    material.SetVector("_Heat2", Source(all, "CoolingUnit_Gen_02", 2.4f));
                }
                else
                    Wear(material, own ? new Color(1.8f, 1.9f, 2f) : new Color(1.75f, 1.8f, 1.88f), 0.2f, 0.48f, 0.4f, 0.55f);
                // the generator room floor used a grate material and the others rubber: replace whichever is there
                floor.sharedMaterials = floor.sharedMaterials.Select(m => material).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(floor);
                created.Add(material); changed++;
            }

            // ---- walls and ceilings
            var generator = interior.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Floor_Generator");
            var soot = Vector4.zero;
            if (generator != null)
            {
                var g = generator.bounds;
                soot = new Vector4(g.min.x - 0.35f, g.min.z - 0.35f, g.max.x + 0.35f, g.max.z + 0.35f);
            }
            var white = Wall("Interior_Wall_White", new Color(1.06f, 1.08f, 1.1f), soot);
            var grey = Wall("Interior_Wall_Grey", new Color(0.68f, 0.74f, 0.8f), soot);
            created.Add(white); created.Add(grey);

            foreach (var renderer in interior.GetComponentsInChildren<Renderer>(true).Concat(exterior.GetComponentsInChildren<Renderer>(true)))
            {
                if (renderer.name.Contains("Airlock") || renderer.name.Contains("Vestibule") || renderer.name.StartsWith("Floor_")) continue;
                bool inside = renderer.transform.IsChildOf(interior);
                var materials = renderer.sharedMaterials;
                bool dirty = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    var swap = materials[i].name == "Plastic_Panel_White" ? white
                             : inside && materials[i].name == "Painted_Metal_Grey" ? grey : null;
                    if (swap == null) continue;
                    materials[i] = swap; dirty = true; changed++;
                }
                if (!dirty) continue;
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = ShaderUtil.ShaderHasError(white.shader);
            return "[ArtStep2] materials=" + created.Count + " slots changed=" + changed + " treadDownloaded=" +
                   (ArtStep1Textures.Find(Tread, "Color") != null) + " shaderError=" + error;
        }

        internal static Material Surface(string name, string id, string fallback, float tile)
        {
            var material = ArtStep1Textures.MaterialAt(name, "OceanSecrets/Interior");
            var colour = ArtStep1Textures.Find(id, "Color");
            material.SetTexture("_BaseMap", colour != null ? ArtStep1Textures.Configure(colour, false, false) : ArtStep1Textures.Pick(null, null, fallback));
            // until the new packs are downloaded, the step 1 metal plates give the relief
            string detail = colour != null ? id : Plates;
            material.SetTexture("_BumpMap", ArtStep1Textures.Pick(detail, "NormalGL", null, true));
            material.SetTexture("_MetalMap", ArtStep1Textures.Pick(colour != null ? id : null, "Metalness", null, false, true));
            material.SetTexture("_RoughMap", ArtStep1Textures.Pick(detail, "Roughness", null, false, true));
            material.SetFloat("_Tile", tile);
            return material;
        }

        internal static void Wear(Material material, Color tint, float metallic, float smoothness, float scuffs, float edgeDirt)
        {
            material.SetColor("_Tint", tint);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_ScuffAmount", scuffs);
            material.SetFloat("_EdgeDirt", edgeDirt);
            material.SetFloat("_NormalStrength", ArtStep1Textures.Find(Tread, "Color") != null ? 1.2f : 0.7f);
            material.SetFloat("_PanelWidth", 0f);
        }

        internal static Material Wall(string name, Color tint, Vector4 soot)
        {
            var material = ArtStep1Textures.MaterialAt(name, "OceanSecrets/Interior");
            bool relief = ArtStep1Textures.Find(Panel, "NormalGL") != null;
            material.SetTexture("_BaseMap", ArtStep1Textures.Pick(null, null, "Painted_Metal_White_BaseColor"));
            // Metal032 supplies surface relief and sheen only; the panels stay painted white
            material.SetTexture("_BumpMap", relief ? ArtStep1Textures.Pick(Panel, "NormalGL", null, true) : null);
            material.SetTexture("_MetalMap", null);
            material.SetTexture("_RoughMap", relief ? ArtStep1Textures.Pick(Panel, "Roughness", null, false, true) : null);
            material.SetColor("_Tint", tint);
            material.SetFloat("_Tile", 2f);
            material.SetFloat("_Metallic", 0.05f);
            material.SetFloat("_Smoothness", 0.35f);
            material.SetFloat("_NormalStrength", 0.5f);
            material.SetFloat("_ScuffAmount", 0f);
            material.SetFloat("_EdgeDirt", 0.6f);
            material.SetFloat("_PanelWidth", 1.2f);
            material.SetFloat("_Detail", 0.22f);
            material.SetFloat("_FloorY", 0.52f);
            material.SetFloat("_CeilingY", 4.22f);
            material.SetVector("_SootRect", soot);
            return material;
        }

        static Vector4 Source(Transform[] all, string name, float radius)
        {
            var t = all.FirstOrDefault(x => x.name == name);
            if (t == null) return Vector4.zero;
            var c = t.GetComponent<Renderer>().bounds.center;
            return new Vector4(c.x, c.z, radius, 0f);
        }
    }
}
#endif
