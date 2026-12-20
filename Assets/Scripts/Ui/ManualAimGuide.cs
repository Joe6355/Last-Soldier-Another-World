#if LAST_SOLDIER_RUSTORE
using UnityEngine;
using UnityEngine.UI;

// One non-interactive mesh below the controls. Project after the camera has followed the player.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ManualAimGuide : Graphic
{
    private const int Dots = 6;
    private const float Step = .44f;
    private readonly Vector3[] points = new Vector3[Dots * CrossbowController.ShotgunSize];
    private int pointCount;
    private Camera worldCamera;

    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
        raycastTarget = false;
    }

    internal void Draw(Camera camera, MobileControls controls, CrossbowController bow, Vector2 direction)
    {
        worldCamera = camera;
        pointCount = 0;
        bool stopAtEnemy = bow.arrowPrefabs[bow.SelectedArrowIndex].GetComponent<ArrowDef>().maxEnemyHits <= 1;
        for (int i = 0; i < bow.ArrowsPerShot; i++)
        {
            bow.GetShotPath(direction, i, out var start, out var heading);
            float obstacle = controls.FirstObstacle(start, (Vector2)start + heading * (Step * Dots), stopAtEnemy);
            for (int j = 1; j <= Dots && j * Step < obstacle; j++)
                points[pointCount++] = start + (Vector3)heading * (j * Step);
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (worldCamera == null || pointCount == 0) return;
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        float pixel = 1f / canvas.scaleFactor;
        float outer = Mathf.Max(2f, Mathf.Round(3f / pixel)) * pixel;
        float inner = outer - Mathf.Max(1f, Mathf.Round(1f / pixel)) * pixel;
        for (int i = 0; i < pointCount; i++)
        {
            var screen = worldCamera.WorldToScreenPoint(points[i]);
            if (screen.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,
                new Vector2(Mathf.Round(screen.x), Mathf.Round(screen.y)), uiCamera, out var center)) continue;
            Square(mesh, center, outer, new Color32(24, 33, 30, 230));
            Square(mesh, center, inner, new Color32(255, 218, 112, 255));
        }
    }

    private static void Square(VertexHelper mesh, Vector2 center, float radius, Color32 tint)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(center + new Vector2(-radius, -radius), tint, Vector2.zero);
        mesh.AddVert(center + new Vector2(-radius,  radius), tint, Vector2.zero);
        mesh.AddVert(center + new Vector2( radius,  radius), tint, Vector2.zero);
        mesh.AddVert(center + new Vector2( radius, -radius), tint, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
#endif
