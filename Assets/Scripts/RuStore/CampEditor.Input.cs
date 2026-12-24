#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RuStoreMenu
{
    public sealed partial class CampEditor
    {
        RectTransform cursor;
        readonly Image[] corners = new Image[8];
        bool multi, pinching, tracking, dragging, previousPoint;
        int finger;
        List<Vector2> stroke = new List<Vector2>(), previousStroke = new List<Vector2>();
        readonly HashSet<int> erased = new HashSet<int>();
        CampKind? eraseKind;
        bool Painting => tool == CampKind.Path && moving == null;
        Vector2 previousFocus, previousFrom, previousTo, down, last, viewport;
        float previousGap, nextDraw;
        Rect headerArea;
        const float MinZoom = 3f;
        float MaxZoom => Mathf.Max(MinZoom, Mathf.Max(ground.bounds.height * .89f, ground.bounds.width * .55f / camera.aspect));
        Camera UiCamera => canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 Focus => RectTransformUtility.WorldToScreenPoint(UiCamera, playArea.TransformPoint(playArea.rect.center));
        bool OnField(Vector2 point) => RectTransformUtility.RectangleContainsScreenPoint(playArea, point, UiCamera);
        Vector2 World(Vector2 screen) => camera.ScreenToWorldPoint(screen);

        void Resize()
        {
            if (panel == null || camera == null) { Canvas.preWillRenderCanvases -= Resize; return; }
            var area = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            LayoutBars(new Rect(area.x / Screen.width, area.y / Screen.height,
                area.width / Screen.width, area.height / Screen.height));
        }

        void LayoutBars(Rect safeArea)
        {
            var size = panel.rect.size;
            if (size == viewport && headerArea == safeArea) return;
            headerArea = safeArea;
            if (viewport.x > 0)
            {
                row.anchoredPosition *= size.x / viewport.x;
                Indicate(-row.anchoredPosition.x / Mathf.Max(1f, (row.anchorMax.x - 1) * size.x * .992f));
            }
            viewport = size;
            float wide = Mathf.InverseLerp(1.8f, 2.15f, size.x / Mathf.Max(size.y, 1));
            float top = .90f - wide * .018f, dock = .148f + wide * .023f, bottom = dock + .085f + wide * .019f;
            // The camera cutout is at the side in landscape. Only the header
            // needs the side margins. Both bottom rows use the full canvas.
            top -= 1 - safeArea.yMax;
            Place(header, safeArea.xMin, top, safeArea.xMax, safeArea.yMax);
            Place(playArea, 0, bottom, 1, top);
            Place(status, 0, dock, 1, bottom);
            Place(shelf, 0, 0, 1, dock);
            Place(tools, 0, 0, 1, dock);
            UpdateCursor();
        }

        void MakeCursor()
        {
            cursor = Node(playArea, "Cursor", .5f, .5f, .5f, .5f);
            for (int i = 0; i < 4; i++)
            {
                int x = i & 1, y = i >> 1;
                for (int j = 0; j < 2; j++)
                {
                    var rect = Node(cursor, "Tip", x, y, x, y);
                    rect.pivot = new Vector2(x, y);
                    rect.sizeDelta = j == 0 ? new Vector2(3, 10) : new Vector2(10, 3);
                    var stroke = rect.gameObject.AddComponent<Image>();
                    stroke.raycastTarget = false;
                    corners[i * 2 + j] = stroke;
                }
            }
        }

        void UpdateCursor()
        {
            bool show = draft.preview.Count > 0;
            cursor.gameObject.SetActive(show);
            if (!show) return;
            var p = draft.preview[draft.preview.Count - 1];
            var half = CampLayout.Size(p.kind, p.turn) * .5f + Vector2.one * .08f;
            var middle = camera.WorldToScreenPoint(p.pos);
            if (!OnField(middle)) { cursor.gameObject.SetActive(false); return; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(playArea, middle, UiCamera, out var center);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(playArea, camera.WorldToScreenPoint(p.pos + half), UiCamera, out var edge);
            cursor.anchoredPosition = center;
            cursor.sizeDelta = Vector2.Max(Vector2.one * 28f, (edge - center) * 2f);
            foreach (var stroke in corners) stroke.color = draft.Error == null ? allowed : denied;
        }

        void Pan(Vector2 shift)
        {
            var focus = World(Focus);
            var target = focus + shift;
            // At full overview the island fits between the toolbars. Do not pan it out of view.
            Vector2 half = ground.bounds.size * (.5f * Mathf.InverseLerp(MaxZoom, MaxZoom * .58f, camera.orthographicSize));
            target = Vector2.Max(ground.bounds.center - half, Vector2.Min(ground.bounds.center + half, target));
            camera.transform.position += (Vector3)(target - focus);
            UpdateCursor();
        }

        void Zoom(float factor) => Zoom(factor, Focus, Focus);

        void Zoom(float factor, Vector2 pivot, Vector2 next)
        {
            var anchor = World(pivot);
            camera.orthographicSize = Mathf.Clamp(camera.orthographicSize * factor, MinZoom, MaxZoom);
            Pan(anchor - World(next));
        }

        // A single finger either pans (overview) or edits (selected tool). Two
        // fingers exclusively control the camera until both have lifted.
        public void Tick()
        {
            if (closed || busy || !panel.gameObject.activeInHierarchy) return;
            int touches = Input.touchCount;
            if (touches == 0) AlignShelf();
            if (touches >= 2)
            {
                StopDrag();
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                var focus = (a.position + b.position) * .5f;
                float gap = Mathf.Max(1, Vector2.Distance(a.position, b.position));
                if (!multi)
                {
                    multi = true;
                    pinching = OnField(a.position) && OnField(b.position);
                }
                else if (touches == 2 && pinching && a.phase != TouchPhase.Began && b.phase != TouchPhase.Began)
                    Zoom(previousGap / gap, previousFocus, focus);
                if (touches > 2) pinching = false;
                previousGap = gap;
                previousFocus = focus;
                return;
            }
            if (multi)
            {
                if (touches == 0) multi = false;
                return;
            }
            if (touches == 1)
            {
                var touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began) Begin(touch.position, touch.fingerId);
                else if (touch.phase == TouchPhase.Canceled || finger != touch.fingerId) StopDrag();
                else if (touch.phase != TouchPhase.Stationary) Move(touch.position, touch.phase == TouchPhase.Ended);
                return;
            }
            if (tracking && finger >= 0) StopDrag();
            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) Begin(mouse, -1);
            else if (Input.GetMouseButtonUp(0)) Move(mouse, true);
            else if (Input.GetMouseButton(0)) Move(mouse, false);
            else if (tracking) StopDrag();
            float wheel = Input.mouseScrollDelta.y;
            if (!tracking && wheel != 0 && OnField(mouse)) Zoom(Mathf.Pow(.85f, wheel), mouse, mouse);
        }

        void Begin(Vector2 screen, int id)
        {
            StopDrag();
            if (!OnField(screen)) return;
            tracking = true;
            finger = id;
            last = down = screen;
            dragging = false;
            previousPoint = hasPoint;
            previousFrom = from;
            previousTo = to;
            if (erasing)
            {
                eraseKind = null;
                erased.Clear();
            }
            if (Painting)
            {
                (previousStroke, stroke) = (stroke, previousStroke);
                stroke.Clear();
                stroke.Add(World(down));
            }
            nextDraw = 0;
        }

        void StopDrag()
        {
            if (!tracking) return;
            tracking = false;
            if (erasing) { ResetTool(); return; }
            if (Painting) (previousStroke, stroke) = (stroke, previousStroke);
            if (!dragging || !tool.HasValue) return;
            hasPoint = previousPoint;
            from = previousFrom;
            to = previousTo;
            Preview();
        }

        void Move(Vector2 screen, bool released)
        {
            if (!tracking) return;
            if (!OnField(screen)) { StopDrag(); return; }
            if (!dragging && Vector2.Distance(screen, down) > Mathf.Max(7, Screen.height * .012f)) dragging = true;
            if (erasing && !released && (!dragging || screen == last)) return;
            if (Painting && dragging)
            {
                Vector2 next = World(screen);
                // Sample input before throttling preview redraws.
                if (stroke.Count == 0 || (next - stroke[stroke.Count - 1]).sqrMagnitude >= .0225f || released)
                    stroke.Add(next);
            }
            if (released) tracking = false;
            if (erasing) Erase(World(last), World(dragging ? screen : down), released);
            else if (!tool.HasValue && dragging) Pan(World(last) - World(screen));
            else if (released || dragging && screen != last && Time.unscaledTime >= nextDraw)
            {
                Gesture(World(down), World(dragging ? screen : down));
                nextDraw = Time.unscaledTime + .04f;
            }
            last = screen;
        }

        void Erase(Vector2 start, Vector2 finish, bool released)
        {
            // Lock each gesture to one layer, so a path can be erased under a lamp or gate.
            int before = erased.Count;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, finish) / .2f));
            for (int i = 0; i <= steps; i++)
            {
                var item = Hit(Vector2.Lerp(start, finish, (float)i / steps), false, eraseKind);
                if (item == null) continue;
                eraseKind = item.kind;
                erased.Add(item.id);
            }
            if (erased.Count == 0) return;
            if (before != erased.Count)
            {
                if (draft.PreviewRemoval(erased))
                {
                    Hint(titles[(int)eraseKind.Value] + "  × " + erased.Count, allowed);
                    UpdateBill();
                }
                else Hint(draft.Error, denied);
                Draw();
            }
            if (!released) return;
            string reason = draft.Error;
            draft.Apply();
            ResetTool();
            if (reason != null) Hint(reason, denied);
        }

        void Gesture(Vector2 start, Vector2 finish)
        {
            if (tool.HasValue)
            {
                if (tool == CampKind.Flowers && moving == null && !hasPoint)
                {
                    var plant = Hit(start, true);
                    if (plant != null)
                    {
                        Pick(CampKind.Flowers, plant);
                        from = start;
                        to = finish == start ? plant.pos : finish;
                        Preview();
                        return;
                    }
                    if (draft.Plan.Free(CampKind.Flowers) == 0)
                    {
                        Hint(CampHomestead.L("Нажмите на цветы, которые хотите перенести или убрать.",
                            "Tap flowers to move or remove them."), Paper);
                        return;
                    }
                }
                from = start;
                to = finish;
                hasPoint = true;
                Preview();
            }
            else if (start != finish) Pan(start - finish);
            else
            {
                var hit = Hit(start);
                if (hit != null) Pick(hit.kind, hit);
                else Hint(CampHomestead.L("Выберите предмет внизу. Сведите два пальца для общего плана.",
                    "Choose an item below. Pinch to zoom out."), Paper);
            }
        }

        CampPiece Hit(Vector2 point, bool flowersOnly = false, CampKind? only = null)
        {
            CampPiece nearest = null;
            float best = float.PositiveInfinity;
            float pad = erasing && dragging ? .07f : Mathf.Clamp(camera.orthographicSize * .035f, .12f, .37f);
            foreach (var p in draft.Plan.pieces)
            {
                if ((only.HasValue && p.kind != only) || (flowersOnly && p.kind != CampKind.Flowers)) continue;
                var delta = point - p.pos;
                var half = CampLayout.Size(p.kind, p.turn) * .5f;
                if (Mathf.Abs(delta.x) > half.x + pad || delta.y < -half.y - pad
                    || delta.y > half.y + pad + CampArt.Rise(p.kind)) continue;
                float distance = delta.sqrMagnitude;
                // The gate is selectable over its path, but a tap beside the rail
                // still reaches the underlying tile.
                if (p.kind == CampKind.Path) distance += 1f;
                if (CampLayout.Rail(p.kind) && Mathf.Abs((p.turn & 1) == 0 ? delta.y : delta.x) < .18f) distance = -.01f;
                if (distance >= best) continue;
                best = distance;
                nearest = p;
            }
            if ((nearest != null && !flowersOnly) || (only.HasValue && only != CampKind.Flowers)) return nearest;
            float radius = Mathf.Min(.16f + pad, .38f);
            foreach (var pair in ground.flowers)
            {
                var p = pair.Value;
                float distance = (point - p.pos).sqrMagnitude;
                if (distance > radius * radius || distance >= best || draft.Plan.picked.Contains(p.id)) continue;
                best = distance;
                nearest = p;
            }
            return nearest;
        }

#if UNITY_EDITOR
        public CampLayout QaPlan => draft.Plan;
        public int QaPreviewCount => draft.preview.Count;
        public int QaCost => draft.Cost;
        public string QaError { get; private set; }
        public void QaPick(CampKind kind) => Pick(kind);
        public void QaDrag(Vector2 start, Vector2 end) => Gesture(start, end);
        public void QaScreenDrag(Vector2 fromPixels, Vector2 toPixels)
        {
            Begin(fromPixels, 0);
            Move((fromPixels + toPixels) * .5f, false);
            Move(toPixels, true);
        }
        public void QaStroke(params Vector2[] points)
        {
            Begin(camera.WorldToScreenPoint(points[0]), 0);
            for (int i = 1; i < points.Length; i++)
                Move(camera.WorldToScreenPoint(points[i]), i == points.Length - 1);
        }

        public void QaAction(string action)
        {
            foreach (var key in panel.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (key.name == action && key.interactable) { key.onClick.Invoke(); return; }
            throw new InvalidOperationException("Недоступна кнопка " + action + ": " + hint.text);
        }
#endif
    }
}
#endif
