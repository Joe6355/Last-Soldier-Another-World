#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using UnityEngine;
using UnityEngine.Tilemaps;

public partial class WaveSpawner
{
    // Zona is the run trigger. The actual shore is stepped, with water inside its bounds.
    // Read just the arena once, before the first spawn. Both grids have 1 m cells.
    bool[,] land;
    Vector2 shoreOrigin, shoreCentre;

    void ReadShore()
    {
        string grid = crimsonArena ? "CrimsonGround" : "Ground";
        var obj = GameObject.Find(grid);
        if (obj == null || !obj.TryGetComponent<Tilemap>(out var map)) return;
        var area = GetComponent<Collider2D>().bounds;
        shoreCentre = area.center;
        var start = map.WorldToCell(area.min);
        var end = map.WorldToCell(area.max);
        var block = new BoundsInt(start.x, start.y, 0, end.x - start.x + 1, end.y - start.y + 1, 1);
        shoreOrigin = map.CellToWorld(block.min);
        var cells = map.GetTilesBlock(block);
        land = new bool[block.size.x, block.size.y];
        int i = 0;
        for (int y = 0; y < block.size.y; y++)
        for (int x = 0; x < block.size.x; x++)
        {
            var tile = cells[i++];
            land[x,y] = tile != null && (tile.name == "sheet_45" || tile.name == "sheet_46");
        }
    }

    bool DryFootprint(Vector2 point, float margin)
    {
        if (land == null) ReadShore();
        if (land == null) return false;
        point -= shoreOrigin;
        int left = Mathf.FloorToInt(point.x - margin), right = Mathf.FloorToInt(point.x + margin);
        int bottom = Mathf.FloorToInt(point.y - margin), top = Mathf.FloorToInt(point.y + margin);
        if (left < 0 || bottom < 0 || right >= land.GetLength(0) || top >= land.GetLength(1)) return false;
        for (int x = left; x <= right; x++)
        for (int y = bottom; y <= top; y++)
            if (!land[x,y]) return false;
        return true;
    }

    // Ranged enemies can back away and direct-transform movement bypasses tile colliders.
    void KeepEnemiesAshore()
    {
        if (!isWaveActive || land == null || Time.timeScale <= 0) return;
        Vector2 centre = shoreCentre;
        foreach (var actor in activeEnemies)
        {
            if (actor == null || !actor.activeInHierarchy) continue;
            Vector3 position = actor.transform.position;
            if (DryFootprint(position, .13f)) continue;
            Vector2 point = position;
            for (int i = 0; i < 80; i++)
            {
                point = Vector2.MoveTowards(point, centre, .32f);
                if (!DryFootprint(point, .35f)) continue;
                actor.transform.position = new Vector3(point.x, point.y, position.z);
                if (actor.TryGetComponent<Rigidbody2D>(out var body)) body.position = point;
                break;
            }
        }
    }

    Vector2 previousOrigin;
    float bearing;
    bool trackingBearing;

    void GuideToObjective(Transform target, bool hunting)
    {
        if (sortieCamera == null || target == null || (Campfire && guardingFire && !arenaCleared))
        {
            trackingBearing = sortiePointer.enabled = false;
            return;
        }
        var camera = sortieCamera;
        var safe = camera.targetTexture == null ? Screen.safeArea : camera.pixelRect;
        Vector3 point = camera.WorldToScreenPoint(target.position);
        bool changed = pointedObjective != target;
        pointedObjective = target;
        // Two thresholds keep a sub-pixel camera oscillation at the edge from blinking the hint.
        float unit = Mathf.Min(safe.width, safe.height);
        float pad = unit * (!changed && trackingBearing ? .065f : .035f);
        var visible = Rect.MinMaxRect(safe.xMin + pad, safe.yMin + pad, safe.xMax - pad, safe.yMax - pad);
        Vector2 hero = arenaPlayer.transform.position;
        Vector2 direction = (Vector2)target.position - hero;
        if (point.z <= 0 || visible.Contains(point) || direction.sqrMagnitude < .01f)
        {
            trackingBearing = sortiePointer.enabled = false;
            return;
        }
        // Keep one marker on a fixed radius. Use the world bearing, independent of camera shake.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        if (!trackingBearing || changed || (hero - previousOrigin).sqrMagnitude > 4f) bearing = angle;
        else if (Mathf.Abs(Mathf.DeltaAngle(bearing, angle)) > .45f)
            bearing = Mathf.LerpAngle(bearing, angle, 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime));
        previousOrigin = hero;
        trackingBearing = true;
        var canvas = sortiePointer.canvas;
        var rect = sortiePointer.rectTransform;
        var rotation = Quaternion.Euler(0, 0, bearing);
        Vector2 origin = camera.WorldToScreenPoint(arenaPlayer.transform.position);
        // Absorb small camera offsets continuously. Snapping back at the edge
        // of a dead zone otherwise jumps several pixels as the soldier runs.
        origin = Vector2.MoveTowards(origin, camera.pixelRect.center, .025f * unit);
        Vector2 marker = origin + (Vector2)(rotation * Vector3.right) * (.116f * unit);
        float size = unit * (hunting ? .057f : .069f);
        marker.x = Mathf.Clamp(marker.x, safe.xMin + size, safe.xMax - size);
        marker.y = Mathf.Clamp(marker.y, safe.yMin + size, safe.yMax - size);
        rect.sizeDelta = Vector2.one * (size / Mathf.Max(.01f, canvas.scaleFactor));
        sortiePointer.color = hunting ? new Color32(255, 153, 114, 255) : Color.white;
        sortiePointer.enabled = RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)rect.parent,
            marker, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var position);
        rect.SetPositionAndRotation(position, rotation);
    }
}
#endif
