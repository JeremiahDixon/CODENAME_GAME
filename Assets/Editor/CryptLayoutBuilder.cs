#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// <summary>
/// Paints the Crimson Crypt (VS 3) layout into the open scene's tilemaps: a walled dungeon hall in the
/// PixelLevels "ThemeAN" stone set with a patterned cross-shaped nave, a colonnade of pillars, four burial
/// chambers in the corners, obelisks, soul-fire fountains, braziers and 2D point lights.
/// Deterministic (fixed seed) and idempotent: every run clears the tilemaps and repaints them.
/// </summary>
public static class CryptLayoutBuilder
{
    const string TILES = "Assets/Tiles & Palettes/Tiles/";
    const string THEME = "ThemeAN";
    const string LIGHTS_ROOT = "CryptLights";

    // Playable area including the outer walls, in cells (1 cell = 1 world unit).
    const int MIN_X = -36, MAX_X = 35, MIN_Y = -26, MAX_Y = 25;
    const int WALL = 2;
    const int NAVE_HALF_WIDTH = 2;
    const int PLAZA_RADIUS = 6;

    // Theme row layout: 0-3 floor, 4-5 bloody floor, 6-9 patterned floor, 10-11 bloody patterned,
    // 17-20 wall with lit torch, 21-26 wall, 27-28 decorated wall.
    static readonly int[] Floor = { 0, 1, 2, 3 };
    static readonly int[] FloorBlood = { 4, 5 };
    static readonly int[] Pattern = { 6, 7, 8, 9 };
    static readonly int[] PatternBlood = { 10, 11 };
    static readonly int[] Torch = { 17, 18, 19, 20 };
    static readonly int[] Wall = { 21, 22, 23, 24, 25, 26 };
    static readonly int[] WallDecor = { 27, 28 };

    static readonly Color TorchLight = new Color(1f, 0.6f, 0.3f);
    static readonly Color BrazierLight = new Color(1f, 0.5f, 0.2f);
    static readonly Color SoulLight = new Color(0.35f, 0.75f, 1f);
    static readonly Color ObeliskLight = new Color(0.65f, 0.45f, 1f);

    struct LightSpot
    {
        public Vector3 position;
        public Color color;
        public float radius;
        public float intensity;
    }

    static System.Random rng;
    static Tilemap ground, middle, terrain, top;
    static readonly Dictionary<string, TileBase> tileCache = new Dictionary<string, TileBase>();
    static readonly List<LightSpot> lights = new List<LightSpot>();
    static readonly List<RectInt> chambers = new List<RectInt>();

    public static void Build()
    {
        rng = new System.Random(4242);
        tileCache.Clear();
        lights.Clear();
        chambers.Clear();

        if (!FindTilemaps()) return;
        foreach (Tilemap tilemap in new[] { ground, middle, terrain, top })
        {
            tilemap.ClearAllTiles();
            tilemap.color = Color.white;
        }

        PaintFloor();
        PaintOuterWalls();
        PaintChambers();
        PaintPillars();
        PaintCenterpiece();
        PaintObelisks();
        ScatterFloorDecor();

        foreach (Tilemap tilemap in new[] { ground, middle, terrain, top })
        {
            tilemap.CompressBounds();
            EditorUtility.SetDirty(tilemap);
        }
        RebuildTerrainCollider();

        BuildLights();
        PlaceStart();
        var camera = Camera.main;
        if (camera != null)
        {
            camera.backgroundColor = new Color(0.05f, 0.03f, 0.07f);
            EditorUtility.SetDirty(camera);
        }
    }

    #region Setup

    static bool FindTilemaps()
    {
        ground = middle = terrain = top = null;
        foreach (Tilemap tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            switch (tilemap.name)
            {
                case "MapGround": ground = tilemap; break;
                case "Middle": middle = tilemap; break;
                case "Terrain": terrain = tilemap; break;
                case "Top": top = tilemap; break;
            }
        }
        if (ground != null && middle != null && terrain != null && top != null) return true;
        Debug.LogError("CryptLayoutBuilder: expected MapGround, Middle, Terrain and Top tilemaps in the scene.");
        return false;
    }

    static TileBase Tile(string name, bool warnIfMissing = true)
    {
        if (tileCache.TryGetValue(name, out TileBase tile)) return tile;
        tile = AssetDatabase.LoadAssetAtPath<TileBase>(TILES + name + ".asset");
        if (tile == null && warnIfMissing) Debug.LogWarning("CryptLayoutBuilder: missing tile " + name);
        tileCache[name] = tile;
        return tile;
    }

    /// <summary>Theme tile by index in its row. Some sets were imported with tiles 20+ named e.g. "ThemeAN120".</summary>
    static TileBase Theme(int[] options)
    {
        int index = options[rng.Next(options.Length)];
        return Tile(THEME + index, warnIfMissing: false) ?? Tile(THEME + "1" + index);
    }

    static bool Chance(double probability) => rng.NextDouble() < probability;

    static Vector3 CellCenter(int x, int y) => ground.GetCellCenterWorld(new Vector3Int(x, y, 0));

    static void AddLight(int x, int y, Color color, float radius, float intensity) =>
        lights.Add(new LightSpot { position = CellCenter(x, y), color = color, radius = radius, intensity = intensity });

    static bool InNave(int x, int y) => Mathf.Abs(x) <= NAVE_HALF_WIDTH || Mathf.Abs(y) <= NAVE_HALF_WIDTH;

    static bool InPlaza(int x, int y) => x * x + y * y <= PLAZA_RADIUS * PLAZA_RADIUS;

    static bool IsOuterWall(int x, int y) =>
        x < MIN_X + WALL || x > MAX_X - WALL || y < MIN_Y + WALL || y > MAX_Y - WALL;

    static bool Occupied(int x, int y)
    {
        var cell = new Vector3Int(x, y, 0);
        return terrain.GetTile(cell) != null || middle.GetTile(cell) != null;
    }

    #endregion

    #region Painting

    /// <summary>Plain stone everywhere; the patterned nave forms a cross through a central plaza.</summary>
    static void PaintFloor()
    {
        for (int x = MIN_X; x <= MAX_X; x++)
        {
            for (int y = MIN_Y; y <= MAX_Y; y++)
            {
                bool patterned = InNave(x, y) || InPlaza(x, y);
                bool bloody = Chance(0.05);
                int[] set = patterned ? (bloody ? PatternBlood : Pattern) : (bloody ? FloorBlood : Floor);
                ground.SetTile(new Vector3Int(x, y, 0), Theme(set));
            }
        }
    }

    /// <summary>Thick boundary walls. The north wall's face carries torches, banners and stained glass.</summary>
    static void PaintOuterWalls()
    {
        int northFace = MAX_Y - WALL + 1;
        for (int x = MIN_X; x <= MAX_X; x++)
        {
            for (int y = MIN_Y; y <= MAX_Y; y++)
            {
                if (!IsOuterWall(x, y)) continue;
                terrain.SetTile(new Vector3Int(x, y, 0), Theme(Chance(0.08) ? WallDecor : Wall));
            }
        }

        for (int x = MIN_X + WALL; x <= MAX_X - WALL; x++)
        {
            var face = new Vector3Int(x, northFace, 0);
            int slot = (x - MIN_X) % 8;
            if (slot == 0)
            {
                terrain.SetTile(face, Theme(Torch));
                AddLight(x, northFace - 1, TorchLight, 5f, 1.1f);
            }
            else if (slot == 4)
            {
                top.SetTile(face, Tile("WindowStained" + rng.Next(4)));
            }
            else if (slot == 2 || slot == 6)
            {
                top.SetTile(face, Tile("BannerC" + rng.Next(3)));
            }
        }

        // Cobwebs in the inner corners.
        top.SetTile(new Vector3Int(MIN_X + WALL, MAX_Y - WALL, 0), Tile("WebFore0"));
        top.SetTile(new Vector3Int(MAX_X - WALL, MAX_Y - WALL, 0), Tile("WebFore1"));
        middle.SetTile(new Vector3Int(MIN_X + WALL, MIN_Y + WALL, 0), Tile("WebBack0"));
        middle.SetTile(new Vector3Int(MAX_X - WALL, MIN_Y + WALL, 0), Tile("WebBack1"));
    }

    /// <summary>
    /// Four burial chambers in the corners, each with two wide doorways facing the nave so the player
    /// can never be trapped. Inside: tombstones, skull piles, candles and webs.
    /// </summary>
    static void PaintChambers()
    {
        foreach (int sx in new[] { -1, 1 })
        {
            foreach (int sy in new[] { -1, 1 })
            {
                int innerX = 22, outerX = MAX_X - WALL; // |x| range of the room, walls included
                int innerY = 14, outerY = MAX_Y - WALL;
                int x0 = sx > 0 ? innerX : -outerX - 1, x1 = sx > 0 ? outerX : -innerX - 1;
                int y0 = sy > 0 ? innerY : -outerY - 1, y1 = sy > 0 ? outerY : -innerY - 1;
                var room = new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
                chambers.Add(room);

                int wallX = sx > 0 ? x0 : x1; // wall facing the nave (vertical)
                int wallY = sy > 0 ? y0 : y1; // wall facing the nave (horizontal)
                int doorY = (y0 + y1) / 2;
                int doorX = (x0 + x1) / 2;

                for (int y = y0; y <= y1; y++)
                {
                    if (Mathf.Abs(y - doorY) <= 1) continue;
                    terrain.SetTile(new Vector3Int(wallX, y, 0), Theme(Wall));
                }
                for (int x = x0; x <= x1; x++)
                {
                    if (Mathf.Abs(x - doorX) <= 1) continue;
                    terrain.SetTile(new Vector3Int(x, wallY, 0), Theme(Chance(0.15) ? WallDecor : Wall));
                }

                FurnishChamber(room, sx, sy, wallX, wallY);
            }
        }
    }

    static void FurnishChamber(RectInt room, int sx, int sy, int wallX, int wallY)
    {
        // Rows of tombstones along the back of the room.
        int backY = sy > 0 ? room.yMax - 1 : room.yMin;
        int rowStep = sy > 0 ? -2 : 2;
        for (int row = 0; row < 2; row++)
        {
            int y = backY + row * rowStep;
            for (int x = room.xMin + 1; x < room.xMax - 1; x += 2)
            {
                if (x == wallX) continue;
                // (The "Grave" tiles carry a grass background, so only the clean Tombstone fits indoors.)
                middle.SetTile(new Vector3Int(x, y, 0), Tile("Tombstone"));
            }
        }

        // Skull piles, candles and a web in the far corner.
        int farX = sx > 0 ? room.xMax - 1 : room.xMin;
        int nearX = sx > 0 ? room.xMin + 1 : room.xMax - 2;
        int midY = (room.yMin + room.yMax) / 2;
        middle.SetTile(new Vector3Int(farX, midY, 0), Tile("TrapSkull" + rng.Next(3)));
        middle.SetTile(new Vector3Int(farX, midY - sy, 0), Tile("TrapSkull" + rng.Next(3)));
        middle.SetTile(new Vector3Int(nearX + sx, midY + sy, 0), Tile("CandlestickA0"));
        middle.SetTile(new Vector3Int(farX, midY + 2 * sy, 0), Tile("CandlestickB0"));
        AddLight(nearX + sx, midY + sy, TorchLight, 3.5f, 0.9f);
        AddLight(farX, midY + 2 * sy, TorchLight, 3.5f, 0.9f);
    }

    /// <summary>A colonnade of 2x2 stone pillars flanking the nave, with braziers at their feet.</summary>
    static void PaintPillars()
    {
        int[] xs = { -27, -18, -9, 8, 17, 26 };
        int[] ys = { -18, -10, 9, 17 };
        int index = 0;
        foreach (int px in xs)
        {
            foreach (int py in ys)
            {
                var pillar = new RectInt(px, py, 2, 2);
                if (OverlapsChamber(pillar, 1)) continue;

                for (int x = px; x < px + 2; x++)
                {
                    for (int y = py; y < py + 2; y++)
                    {
                        // Lit torch on the pillar's south face every few pillars.
                        bool torchFace = y == py && x == px && index % 3 == 0;
                        terrain.SetTile(new Vector3Int(x, y, 0), Theme(torchFace ? Torch : Wall));
                    }
                }

                if (index % 3 == 0) AddLight(px, py - 1, TorchLight, 4f, 0.9f);
                if (index % 2 == 1)
                {
                    var foot = new Vector3Int(px + 2, py, 0);
                    middle.SetTile(foot, Tile("Brazier" + rng.Next(4)));
                    AddLight(foot.x, foot.y, BrazierLight, 4.5f, 1.1f);
                }
                index++;
            }
        }
    }

    static bool OverlapsChamber(RectInt area, int margin)
    {
        var grown = new RectInt(area.xMin - margin, area.yMin - margin, area.width + margin * 2, area.height + margin * 2);
        foreach (RectInt room in chambers)
        {
            if (room.Overlaps(grown)) return true;
        }
        return false;
    }

    /// <summary>The central plaza: four blue soul-fire fountains and a ring of blood-red candles.</summary>
    static void PaintCenterpiece()
    {
        foreach (var offset in new[] { new Vector2Int(-4, -4), new Vector2Int(4, -4), new Vector2Int(-4, 4), new Vector2Int(4, 4) })
        {
            middle.SetTile(new Vector3Int(offset.x, offset.y, 0), Tile("Fountain" + rng.Next(6)));
            AddLight(offset.x, offset.y, SoulLight, 4.5f, 1.2f);
        }
        foreach (var offset in new[] { new Vector2Int(0, 6), new Vector2Int(0, -6), new Vector2Int(6, 0), new Vector2Int(-6, 0) })
        {
            middle.SetTile(new Vector3Int(offset.x, offset.y, 0), Tile("CandlestickB1"));
        }
    }

    /// <summary>Glowing crystal obelisks at each end of the nave (base collides, top is drawn over the player).</summary>
    static void PaintObelisks()
    {
        int north = MAX_Y - WALL - 2, south = MIN_Y + WALL + 1, west = MIN_X + WALL + 2, east = MAX_X - WALL - 2;
        foreach (var spot in new[] { new Vector2Int(-3, north), new Vector2Int(3, north), new Vector2Int(-3, south), new Vector2Int(3, south),
                                     new Vector2Int(west, 3), new Vector2Int(west, -3), new Vector2Int(east, 3), new Vector2Int(east, -3) })
        {
            int variant = rng.Next(3);
            terrain.SetTile(new Vector3Int(spot.x, spot.y, 0), Tile("ObeliskBackA" + variant));
            top.SetTile(new Vector3Int(spot.x, spot.y + 1, 0), Tile("ObeliskForeA" + variant));
            AddLight(spot.x, spot.y, ObeliskLight, 4f, 0.9f);
        }
    }

    /// <summary>Blood splatters, cracks and the odd bone pile across open floor.</summary>
    static void ScatterFloorDecor()
    {
        for (int x = MIN_X + WALL; x <= MAX_X - WALL; x++)
        {
            for (int y = MIN_Y + WALL; y <= MAX_Y - WALL; y++)
            {
                if (Occupied(x, y) || InPlaza(x, y)) continue;
                var cell = new Vector3Int(x, y, 0);
                double roll = rng.NextDouble();
                if (roll < 0.025) middle.SetTile(cell, Tile("BloodFloor" + rng.Next(38)));
                else if (roll < 0.035) middle.SetTile(cell, Tile((rng.Next(2) == 0 ? "CrackA" : "CrackB") + rng.Next(3)));
                else if (roll < 0.039 && !InNave(x, y)) middle.SetTile(cell, Tile("TrapSkull" + rng.Next(3)));
            }
        }
    }

    #endregion

    /// <summary>
    /// Tiles painted from script don't invalidate the composite collider's saved geometry, which would
    /// otherwise keep the old layout's shapes (invisible blockers) and leave the new walls hollow.
    /// Re-enabling the tilemap collider forces a full rebuild; the result is saved with the scene.
    /// </summary>
    static void RebuildTerrainCollider()
    {
        var tilemapCollider = terrain.GetComponent<TilemapCollider2D>();
        var composite = terrain.GetComponent<CompositeCollider2D>();
        if (tilemapCollider == null) return;

        tilemapCollider.enabled = false;
        tilemapCollider.enabled = true;
        tilemapCollider.ProcessTilemapChanges();
        if (composite != null)
        {
            composite.GenerateGeometry();
            EditorUtility.SetDirty(composite);
        }
        EditorUtility.SetDirty(tilemapCollider);
    }

    #region Lights & start

    static void BuildLights()
    {
        Light2D global = null;
        foreach (Light2D light in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light.lightType == Light2D.LightType.Global) global = light;
        }

        GameObject old = GameObject.Find(LIGHTS_ROOT);
        if (old != null) Object.DestroyImmediate(old);
        if (global == null) return;

        // Dim, cool ambient so the fires and crystals carry the mood.
        global.color = new Color(0.72f, 0.68f, 0.95f);
        global.intensity = 0.5f;
        EditorUtility.SetDirty(global);

        var root = new GameObject(LIGHTS_ROOT);
        var globalSo = new SerializedObject(global);
        SerializedProperty sortingLayers = globalSo.FindProperty("m_ApplyToSortingLayers");

        int index = 0;
        foreach (LightSpot spot in lights)
        {
            var go = new GameObject("Light" + index++);
            go.transform.SetParent(root.transform, false);
            go.transform.position = spot.position;
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = spot.color;
            light.intensity = spot.intensity;
            light.pointLightOuterRadius = spot.radius;
            light.pointLightInnerRadius = spot.radius * 0.15f;
            light.falloffIntensity = 0.6f;

            // Light the same sorting layers as the scene's global light.
            if (sortingLayers != null)
            {
                var lightSo = new SerializedObject(light);
                lightSo.CopyFromSerializedProperty(sortingLayers);
                lightSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    static void PlaceStart()
    {
        GameObject start = GameObject.Find("StartPosition");
        if (start == null) return;
        start.transform.position = CellCenter(0, -1);
        EditorUtility.SetDirty(start);
    }

    #endregion
}
#endif
