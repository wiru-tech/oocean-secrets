#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OceanSecrets.MarineLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Marine life: makes the creature materials, switches off the old motionless fish / jellyfish / crabs (they are
    /// kept in the scene) and adds the FishManager with places taken from the scene. Safe to run again.
    /// </summary>
    public static class ArtStep5MarineLife
    {
        const string ManagerObject = "OceanSecrets_MarineLife";
        static readonly Regex Replaced = new Regex(@"^(Fish_Tropical|Fish_Reef|Jellyfish|Crab)_\d+");

        [MenuItem("OceanSecrets/Art/Step 5 - Marine life")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep5] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep5] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var old = all.Where(t => Replaced.IsMatch(t.name) && (t.parent == null || !Replaced.IsMatch(t.parent.name))).OrderBy(t => t.name).ToArray();
            var reef = all.FirstOrDefault(t => t.name == "03_CoralReef");
            if (reef == null) return "[ArtStep5] reef not found in " + scene.path;

            var crabSpots = old.Where(t => t.name.StartsWith("Crab")).Select(Middle).ToList();
            foreach (var spot in new[] { new Vector3(-6, 3, -74), new Vector3(8, 3, -78), new Vector3(-12, 3, -82), new Vector3(16, 3, -70), new Vector3(2, 3, -90) })
                crabSpots.Add(Floor(spot));

            var jellySpots = new List<Vector3>
            {
                new Vector3(-50f, 19f, 22f), new Vector3(-46f, 17f, 31f), new Vector3(-54f, 21f, 28f), new Vector3(-43f, 15f, 18f)     // cave entrance
            };
            jellySpots.AddRange(old.Where(t => t.name.StartsWith("Jellyfish")).Select(Middle).Take(5));

            var tropicalSpots = CoralSpots(reef, 11);
            foreach (var t in old)
            {
                t.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
            }

            var holder = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ManagerObject);
            if (holder == null) { holder = new GameObject(ManagerObject); SceneManager.MoveGameObjectToScene(holder, scene); }
            var m = holder.GetComponent<FishManager>();
            if (m == null) m = holder.AddComponent<FishManager>();

            m.sardine = Skin("Life_Sardine", 0, 0.24f, Color.white, Color.black, 0.7f, 0.35f, 0.3f, 0.09f, 13f, 6f);
            m.sardine.SetFloat("_Iridescence", 1.1f);
            m.clownfish = Skin("Life_Clownfish", 1, 0.28f, new Color(0.96f, 0.96f, 0.93f), new Color(0.05f, 0.03f, 0.02f), 0.45f, 0f, 0.35f, 0.08f, 10f, 5f);
            m.angelfish = Skin("Life_Angelfish", 2, 0.36f, new Color(0.1f, 0.3f, 0.85f), new Color(0.04f, 0.06f, 0.2f), 0.45f, 0f, 0.32f, 0.055f, 8f, 5f);
            m.parrotfish = Skin("Life_Parrotfish", 3, 0.46f, new Color(0.9f, 0.38f, 0.62f), new Color(0.95f, 0.8f, 0.25f), 0.45f, 0f, 0.3f, 0.065f, 8f, 5.5f);
            m.tuna = Skin("Life_Tuna", 0, 0.85f, Color.white, Color.black, 0.7f, 0.35f, 0.2f, 0.06f, 6.5f, 5.5f);
            m.tuna.SetFloat("_Iridescence", 0.25f);
            m.grouper = Skin("Life_Grouper", 4, 0.95f, new Color(0.22f, 0.2f, 0.16f), Color.black, 0.35f, 0f, 0.18f, 0.055f, 4.5f, 5f);
            m.shark = Skin("Life_Shark", 6, 1.5f, Color.white, Color.black, 0.4f, 0f, 0.2f, 0.07f, 4.2f, 5f);
            m.turtle = Skin("Life_Turtle", 5, 0.9f, new Color(0.68f, 0.62f, 0.38f), new Color(0.36f, 0.2f, 0.08f), 0.35f, 0f, 0.22f, 0f, 0f, 0f);
            m.crab = Skin("Life_Crab", 0, 0.2f, Color.white, Color.black, 0.45f, 0f, 0.22f, 0f, 0f, 0f);
            m.octopus = Skin("Life_Octopus", 0, 0.4f, Color.white, Color.black, 0.5f, 0f, 0.5f, 0f, 0f, 0f);
            string camo = "none";
            var wall = all.Where(t => t.name.StartsWith("Ship_Corridor_Walls") || t.name.StartsWith("Ship_Engine_Block"))
                          .OrderBy(t => t.name.StartsWith("Ship_Corridor") ? 0 : 1)
                          .Select(t => t.GetComponent<Renderer>()).FirstOrDefault(r => r != null && r.sharedMaterial != null);
            if (wall != null)
            {
                var w = wall.sharedMaterial;
                var texture = w.HasProperty("_BaseMap") ? w.GetTexture("_BaseMap") : null;
                var tint = w.HasProperty("_BaseColor") ? w.GetColor("_BaseColor") : w.HasProperty("_Tint") ? w.GetColor("_Tint") : Color.gray;
                m.octopus.SetTexture("_CamoMap", texture);
                m.octopus.SetColor("_CamoTint", tint);
                m.octopus.SetFloat("_CamoMetallic", w.HasProperty("_Metallic") ? w.GetFloat("_Metallic") : 0f);
                m.octopus.SetFloat("_CamoSmoothness", w.HasProperty("_Smoothness") ? w.GetFloat("_Smoothness") : 0.2f);
                camo = w.name;
            }
            m.octopus.SetFloat("_Camo", 1f);

            string nest = FindNest(all, m.octopusSearch, out m.octopusPosition, out m.octopusNormal);

            m.jellyBell = ArtStep1Textures.MaterialAt("Life_JellyBell", "OceanSecrets/Jellyfish");
            m.jellyTentacle = ArtStep1Textures.MaterialAt("Life_JellyTentacle", "OceanSecrets/JellyTentacle");

            m.tropicalSpots = tropicalSpots.ToArray();
            m.jellySpots = jellySpots.ToArray();
            m.crabSpots = crabSpots.ToArray();
            EditorUtility.SetDirty(m);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = new[] { "OceanSecrets/Creature", "OceanSecrets/Jellyfish", "OceanSecrets/JellyTentacle" }.Any(n => ShaderUtil.ShaderHasError(Shader.Find(n)));
            return "[ArtStep5] old creatures switched off=" + old.Length + " tropical=" + tropicalSpots.Count + " jelly=" + jellySpots.Count +
                   " crabs=" + crabSpots.Count + " camo=" + camo + " octopusWall=" + nest + " shaderError=" + error;
        }

        /// <summary>
        /// A wall the player can really see for the octopus. Collision proxies do not match the wreck exactly, so the
        /// visible meshes get temporary colliders: the spot needs wall behind its whole body and open water in front.
        /// </summary>
        static string FindNest(Transform[] all, Vector3 search, out Vector3 position, out Vector3 normal)
        {
            position = Vector3.zero; normal = Vector3.zero;
            var temporary = new List<MeshCollider>();
            var holders = new List<GameObject>();
            foreach (var t in all.Where(t => t.name.StartsWith("Ship_")))
            {
                var filter = t.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !t.gameObject.activeInHierarchy) continue;
                var holder = new GameObject("temp_nest") { hideFlags = HideFlags.HideAndDontSave };
                holder.transform.SetPositionAndRotation(t.position, t.rotation);
                holder.transform.localScale = t.lossyScale;
                var collider = holder.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                temporary.Add(collider); holders.Add(holder);
            }
            Physics.SyncTransforms();

            bool Nearest(Vector3 from, Vector3 direction, float distance, out RaycastHit best, out string owner)
            {
                best = default; owner = null; float d = distance;
                for (int i = 0; i < temporary.Count; i++)
                    if (temporary[i].Raycast(new Ray(from, direction), out var hit, d)) { d = hit.distance; best = hit; owner = temporary[i].sharedMesh.name; }
                return owner != null;
            }

            string found = "none";
            float score = float.MaxValue;
            for (float x = -4f; x <= 4f; x += 0.5f)
            for (float z = -2.5f; z <= 6f; z += 0.5f)
            for (float y = -0.4f; y <= 0.8f; y += 0.3f)
            for (int a = 0; a < 16; a++)
            {
                Vector3 from = search + new Vector3(x, y, z);
                Vector3 direction = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
                if (!Nearest(from, direction, 1.5f, out var hit, out var owner)) continue;
                Vector3 n = Vector3.Dot(hit.normal, direction) > 0f ? -hit.normal : hit.normal;
                if (Mathf.Abs(n.y) > 0.3f) continue;
                float cost = (hit.point - search).magnitude + (owner.Contains("Corridor") ? 0f : 1.5f);
                if (cost >= score) continue;
                Vector3 side = Vector3.Cross(Vector3.up, n).normalized;
                bool good = true;
                foreach (var o in new[] { side * 0.35f, -side * 0.35f, Vector3.up * 0.35f, Vector3.down * 0.3f })
                    good &= Nearest(hit.point + n * 0.4f + o, -n, 0.6f, out var back, out _) && Mathf.Abs(back.distance - 0.4f) < 0.08f;
                if (!good) continue;
                foreach (var o in new[] { Vector3.zero, side * 0.3f, -side * 0.3f, Vector3.up * 0.3f })
                    good &= !Nearest(hit.point + n * 0.05f + o, (n + Vector3.up * 0.15f).normalized, 1.8f, out _, out _);
                // there must be floor under the water in front, so the player can get there
                good &= Physics.Raycast(hit.point + n * 1f, Vector3.down, out var floor, 4f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y - floor.point.y > 0.35f;
                if (!good) continue;
                score = cost; position = hit.point + n * 0.03f; normal = n; found = owner + " " + position.ToString("F2");
            }
            foreach (var h in holders) Object.DestroyImmediate(h);
            Physics.SyncTransforms();
            return found;
        }

        static Material Skin(string name, int pattern, float length, Color a, Color b, float smoothness, float metallic, float selfLight, float wiggle, float speed, float wave)
        {
            var m = ArtStep1Textures.MaterialAt(name, "OceanSecrets/Creature");
            m.SetColor("_Tint", Color.white);
            m.SetFloat("_Pattern", pattern);
            m.SetFloat("_Length", length);
            m.SetColor("_ColorA", a);
            m.SetColor("_ColorB", b);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_SelfLight", selfLight);
            m.SetFloat("_Iridescence", 0f);
            m.SetFloat("_Wiggle", wiggle);
            m.SetFloat("_WiggleSpeed", speed);
            m.SetFloat("_WiggleWave", wave);
            m.SetFloat("_Camo", 0f);
            return m;
        }

        // works for switched-off objects too
        static Vector3 Middle(Transform t)
        {
            var filters = t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            if (filters.Length == 0) return t.position;
            var sum = Vector3.zero;
            foreach (var f in filters) sum += f.transform.TransformPoint(f.sharedMesh.bounds.center);
            return sum / filters.Length;
        }

        static Vector3 Floor(Vector3 spot)
        {
            Physics.SyncTransforms();
            return Physics.Raycast(spot, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : spot;
        }

        /// <summary>Spots just above corals, spread as far from each other as possible.</summary>
        static List<Vector3> CoralSpots(Transform reef, int count)
        {
            var tops = reef.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterial != null && r.sharedMaterial.name.Contains("Coral_") && r.bounds.size.y > 0.5f)
                .Select(r => new Vector3(r.bounds.center.x, r.bounds.max.y + 0.7f, r.bounds.center.z))
                .Where(p => Mathf.Abs(p.x) < 36f && p.z > 52f && p.z < 104f)
                .ToList();
            var spots = new List<Vector3>();
            if (tops.Count == 0) return spots;
            spots.Add(tops.OrderBy(p => (p - new Vector3(-6f, 3f, 70f)).sqrMagnitude).First());
            while (spots.Count < count && spots.Count < tops.Count)
                spots.Add(tops.OrderByDescending(p => spots.Min(s => (s - p).sqrMagnitude) - 0.12f * (p - new Vector3(0f, 3f, 74f)).sqrMagnitude).First());
            return spots;
        }
    }
}
#endif
