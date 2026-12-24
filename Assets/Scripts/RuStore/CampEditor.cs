#if LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UiButton = UnityEngine.UI.Button;
using static CampHomestead;

public sealed partial class RuStoreMenu
{
    public sealed partial class CampEditor
    {
        readonly string[] titles = { L("Грядка", "Bed"), L("Тропинка", "Path"), L("Забор", "Fence"), L("Калитка", "Gate"),
            L("Скамья", "Bench"), L("Фонарь", "Lamp"), L("Яблоня", "Apple tree"), L("Курица", "Chicken"),
            L("Цветы", "Flowers"), L("Бочка", "Barrel"), L("Дрова", "Logs"), L("Кашпо", "Planter"),
            L("Указатель", "Signpost"), L("Ель", "Pine"), L("Костёр", "Fire pit"), L("Знамя", "Banner"), L("Портал", "Portal") };
        readonly string[] modes = { L("Авто вечером", "Auto at dusk"), L("Свет всегда", "Always on"), L("Свет выкл.", "Off") };
        static readonly Color32 green = new Color32(35, 68, 59, 255);
        static readonly Color32 denied = new Color32(255, 146, 121, 255);
        static readonly Color32 allowed = new Color32(179, 238, 159, 255);

        readonly Camera camera;
        readonly Vector3 originalPosition;
        readonly float originalSize;
        readonly CampLayout current;
        readonly CampGround ground;
        readonly int coins;
        readonly CampDraft draft;
        readonly Action<CampLayout, List<CampPiece>, bool> render;
        readonly Func<CampLayout, int, bool> commit;
        readonly Action exit;
        readonly Canvas canvas;
        const int VisibleItems = 8;
        readonly ScrollRect scroll;
        readonly RectTransform panel, playArea, header, status, shelf, tools, row, indicator;
        readonly UiButton undo, redo, save, rotate, light, remove, back, apply;
        readonly UiButton[] edits;
        readonly UiButton eraser;
        bool erasing;
        readonly TMP_Text wallet, hint, selectedName, details;
        readonly TMP_Text[] stocks;
        readonly Image selectedImage;
        CampKind? tool;
        CampPiece moving;
        int turn, mode;
        Vector2 from, to;
        bool hasPoint, closed, busy;

        public CampEditor(RectTransform safe, Camera camera, CampLayout current, CampGround ground, int coins,
            Action<CampLayout, List<CampPiece>, bool> render, Func<CampLayout, int, bool> commit, Action exit)
        {
            this.camera = camera;
            this.current = current;
            this.ground = ground;
            this.coins = coins;
            this.render = render;
            this.commit = commit;
            this.exit = exit;
            originalPosition = camera.transform.position;
            originalSize = camera.orthographicSize;
            draft = new CampDraft(current, ground, coins, L);
            stocks = new TMP_Text[titles.Length];
            canvas = safe.GetComponentInParent<Canvas>().rootCanvas;
            panel = Node(safe, "CampEditor", 0, 0, 1, 1);
            panel.gameObject.AddComponent<Image>().color = Color.clear;
            playArea = Node(panel, "Ground", 0, 0, 1, 1);
            MakeCursor();
            header = Strip("Header");
            var title = Label(header, "Heading", L("Моя база", "My base"), .012f, .09f, .18f, .91f, 32);
            SetHeading(title);
            wallet = Label(header, "Wallet", "", .18f, .025f, .39f, .975f, 23);
            undo = Key(header, "Undo", L("Шаг назад", "Undo"), .40f, .534f, Undo);
            redo = Key(header, "Redo", L("Повтор", "Redo"), .54f, .66f, Redo);
            Key(header, "Cancel", L("Отмена", "Cancel"), .675f, .805f, Cancel);
            save = Key(header, "Save", L("Сохранить", "Save"), .811f, .993f, Save, true);
            status = Strip("Hint");
            hint = Label(status, "Message", "", .016f, .09f, .719f, .91f, 24);
            hint.alignment = TextAlignmentOptions.MidlineLeft;
            eraser = Key(status, "Eraser", L("Ластик", "Eraser"), .729f, .851f, ToggleEraser);
            Key(status, "ZoomOut", "-", .857f, .922f, () => Zoom(1.25f));
            Key(status, "ZoomIn", "+", .928f, .993f, () => Zoom(.8f));

            shelf = Strip("Inventory");
            var viewport = Node(shelf, "Viewport", .004f, .04f, .996f, 1);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            float fraction = (float)VisibleItems / titles.Length;
            row = Node(viewport, "Items", 0, 0, 1 / fraction, 1);
            row.pivot = new Vector2(0, .5f);
            row.anchoredPosition = Vector2.zero;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.decelerationRate = .025f;
            scroll.viewport = viewport;
            scroll.content = row;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 90;
            indicator = Icon(shelf, "Position", .008f, .02f, .008f + fraction, .061f).rectTransform;
            indicator.GetComponent<Image>().color = Brass;
            scroll.onValueChanged.AddListener(offset => Indicate(offset.x));
            for (int i = 0; i < titles.Length; i++)
            {
                var kind = (CampKind)i;
                var key = Key(row, kind.ToString(), titles[i], (i + .034f) / titles.Length,
                    (i + .966f) / titles.Length, () => Pick(kind));
                var label = key.GetComponentInChildren<TMP_Text>();
                Place(label.transform, .02f, .274f, .98f, .55f);
                label.fontSizeMax = 23;
                Icon(key.transform, "Item", .15f, .56f, .85f, .96f).sprite = CampArt.Item(kind);
                stocks[i] = Label(key.transform, "Stock", "", .03f, .03f, .97f, .267f, 19);
            }

            tools = Strip("Placement");
            selectedImage = Icon(tools, "Item", .018f, .13f, .092f, .87f);
            selectedName = Label(tools, "Selected", "", .10f, .48f, .277f, .91f, 27);
            selectedName.alignment = TextAlignmentOptions.MidlineLeft;
            details = Label(tools, "Details", "", .1f, .10f, .277f, .49f, 22);
            details.alignment = TextAlignmentOptions.MidlineLeft;
            rotate = Key(tools, "Rotate", L("Поворот", "Rotate"), 0, 1, Rotate);
            light = Key(tools, "Light", modes[0], 0, 1, Light);
            remove = Key(tools, "Remove", L("Убрать", "Remove"), 0, 1, Remove);
            back = Key(tools, "CancelPreview", L("Назад", "Back"), 0, 1, ResetTool);
            apply = Key(tools, "Apply", L("Поставить", "Place"), 0, 1, Apply, true);
            edits = new[] { rotate, light, remove, back, apply };
            Resize();
            Canvas.preWillRenderCanvases += Resize;
            camera.orthographicSize = Mathf.Clamp(Mathf.Max(originalSize * 1.16f, 8.88f), MinZoom, MaxZoom);
            Pan((Vector2)originalPosition - World(Focus));
            ResetTool();
        }

        void AlignShelf()
        {
            if (!shelf.gameObject.activeInHierarchy || Input.GetMouseButton(0) ||
                Mathf.Abs(scroll.velocity.x) > scroll.viewport.rect.width * .42f) return;
            float current = scroll.horizontalNormalizedPosition;
            float steps = titles.Length - VisibleItems;
            float goal = Mathf.Round(current * steps) / steps;
            scroll.StopMovement();
            if (Mathf.Abs(current - goal) > .00001f)
                scroll.horizontalNormalizedPosition = Mathf.MoveTowards(current, goal, Time.unscaledDeltaTime * .68f);
        }

        void Indicate(float position)
        {
            float width = .984f / row.anchorMax.x;
            float x = .008f + Mathf.Clamp01(position) * (.984f - width);
            Place(indicator, x, .02f, x + width, .061f);
        }

        void ToggleEraser()
        {
            erasing = !erasing;
            ResetTool();
        }

        RectTransform Strip(string name)
        {
            var bar = Node(panel, name, 0, 0, 1, 1);
            bar.gameObject.AddComponent<Image>().color = Ink;
            Frame(bar);
            return bar;
        }

        static TMP_Text Label(Transform item, string name, string value, float x, float y, float right, float top, int size)
        {
            var text = Text(Node(item, name, x, y, right, top), "Text", value, size);
            text.color = Paper;
            return text;
        }

        static Image Icon(Transform parent, string name, float x, float y, float right, float top)
        {
            var image = Node(parent, name, x, y, right, top).gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        UiButton Key(Transform parent, string name, string text, float left, float right, Action action, bool accent = false)
        {
            var key = Button(parent, name, text, left, .08f, right, .92f, () =>
            {
                if (!closed && !busy && !multi && Input.touchCount <= 1) action();
            });
            key.image.color = accent ? Brass : green;
            var label = key.GetComponentInChildren<TMP_Text>();
            label.fontSizeMax = 24;
            label.color = accent ? Ink : Paper;
            Place(label.transform, .045f, .04f, .955f, .96f);
            return key;
        }

        static void Enable(UiButton key, bool active, bool accent = false)
        {
            key.interactable = active;
            key.image.color = active ? accent ? Brass : green : Ink;
            key.GetComponentInChildren<TMP_Text>(true).color = active ?
                accent ? Ink : Paper : new Color32(153, 162, 150, 255);
        }

        string Stock(CampKind kind)
        {
            int free = draft.Plan.Free(kind);
            if (free > 0) return L("В запасе ", "In stock ") + free;
            if (kind == CampKind.Portal) return L("На карте", "On map");
            if (kind == CampKind.Flowers) return L("С карты", "On map");
            if (draft.Plan.Count(kind) >= CampLayout.Limit(kind)) return L("Предел", "Limit");
            return CampLayout.Price(kind) + L(" монет", " coins");
        }

        void Hint(string message, Color32 color)
        {
            hint.text = message;
            hint.color = color;
#if UNITY_EDITOR
            QaError = color.Equals(denied) ? message : null;
#endif
        }

        void UpdateBill()
        {
            int total = draft.NextCost;
            wallet.text = coins.ToString("N0") + L(" монет\nК оплате ", " coins\nTotal ") + total;
            wallet.color = total > coins ? denied : Brass;
        }

        void ResetTool()
        {
            tool = null;
            moving = null;
            hasPoint = false;
            draft.Discard();
            tools.gameObject.SetActive(false);
            shelf.gameObject.SetActive(true);
            for (int i = 0; i < stocks.Length; i++)
            {
                var kind = (CampKind)i;
                stocks[i].text = Stock(kind);
                stocks[i].color = draft.Plan.Free(kind) > 0 ? Paper : Brass;
            }
            Enable(undo, draft.CanUndo);
            Enable(redo, draft.CanRedo);
            Enable(save, true, true);
            UpdateBill();
            Enable(eraser, true, erasing);
            Hint(erasing ? L("Ведите по предметам одного вида. Два пальца для обзора.",
                "Swipe over items of one kind. Pan with two fingers.") :
                L("Листайте предметы внизу. Коснитесь объекта на карте, чтобы перенести.",
                    "Swipe the row below. Tap an object on the map to move it."), Paper);
            Draw();
        }

        void Pick(CampKind kind, CampPiece item = null)
        {
            if (kind == CampKind.Portal && item == null && draft.Plan.Free(kind) <= 0)
            {
                Hint(L("Нажми на оранжевый портал на карте, чтобы перенести или убрать его.",
                    "Tap an orange portal on the map to move or remove it."), Paper);
                return;
            }
            erasing = false;
            Enable(eraser, true);
            stroke.Clear();
            previousStroke.Clear();
            tool = kind;
            moving = item;
            turn = item?.turn ?? 0;
            if (kind == CampKind.Flowers && item == null && draft.Plan.Free(kind) > 0)
                turn = ground.flowers[draft.Plan.picked[draft.Plan.picked.Count - 1]].turn;
            mode = item?.light ?? 0;
            hasPoint = item != null;
            if (hasPoint) from = to = item.pos;
            draft.Discard();
            shelf.gameObject.SetActive(false);
            tools.gameObject.SetActive(true);
            Enable(undo, false);
            Enable(redo, false);
            Enable(save, false);
            rotate.gameObject.SetActive(kind != CampKind.Path && kind != CampKind.Chicken && kind != CampKind.Portal);
            rotate.GetComponentInChildren<TMP_Text>(true).text = (int)kind >= (int)CampKind.Flowers ? L("Вид", "Style") : L("Поворот", "Rotate");
            light.gameObject.SetActive(CampLayout.LightSource(kind));
            remove.gameObject.SetActive(item != null);
            int visible = 0;
            foreach (var key in edits) if (key.gameObject.activeSelf) visible++;
            float x = .28f, advance = .717f / visible;
            foreach (var key in edits)
            {
                if (!key.gameObject.activeSelf) continue;
                Place(key.transform, x + .004f, .14f, x + advance - .004f, .86f);
                x += advance;
            }
            selectedName.text = titles[(int)kind];
            Preview();
        }

        void Preview()
        {
            var kind = tool.Value;
            if (hasPoint) draft.Preview(kind, from, to, turn, mode, moving, Painting ? stroke : null);
            else draft.Discard();
            bool valid = draft.Error == null;
            bool line = moving == null && (kind == CampKind.Fence || kind == CampKind.Path);
            selectedImage.sprite = CampArt.Item(kind, turn, mode == 1);
            light.GetComponentInChildren<TMP_Text>(true).text = modes[mode];
            apply.GetComponentInChildren<TMP_Text>().text = draft.Replacing ? L("Заменить", "Replace") :
                moving != null ? L("Готово", "Done") : line ? L("Проложить", "Build") : L("Поставить", "Place");
            Enable(rotate, !draft.Replacing);
            Enable(apply, hasPoint && valid, true);
            int delta = draft.NextCost - draft.Cost;
            details.text = !hasPoint ? Stock(kind) : (line ? draft.preview.Count + L(" м   ", " m   ") : "") +
                (delta > 0 ? "+" + delta + L(" монет", " coins") : delta < 0 ?
                    delta + L(" к оплате", " off total") : L("Бесплатно", "Free"));
            details.color = delta > 0 ? Brass : Paper;
            UpdateBill();
            if (!valid) Hint(draft.Error, denied);
            else if (moving != null && moving.HasCrop) Hint(L("При переносе посев сохранится. Убрать грядку можно после сбора.",
                "Moving keeps the crops. Harvest the bed before removing it."), Paper);
            else if (draft.Replacing && delta < 0) Hint(L("При замене сумма к оплате уменьшится на ", "Replacing this lowers the bill by ") +
                (-delta) + L(" монет.", " coins."), Paper);
            else if (draft.Replacing) Hint(L("Старый участок вернётся в запас. Нажмите «Заменить».",
                "The old section goes back into stock. Tap Replace."), Paper);
            else if (kind == CampKind.Portal) Hint(L("Для перехода поставь оба оранжевых портала.",
                "Place both orange portals to travel between them."), Paper);
            else if (hasPoint) Hint(L("Передвиньте пальцем или подтвердите. Для обзора используйте два пальца.",
                "Drag to move or confirm placement. Use two fingers to pan and zoom."), allowed);
            else if (kind == CampKind.Path) Hint(L("Веди пальцем по земле. Тропинка повторит твой путь.", "Drag to paint a winding trail."), Paper);
            else if (line) Hint(L("Проведите линию по земле. Для обзора используйте два пальца.",
                "Draw a line on the ground. Use two fingers to pan and zoom."), Paper);
            else if (kind == CampKind.Flowers) Hint(draft.Plan.Free(kind) > 0
                ? L("Выберите свободное место или нажмите на другие цветы.", "Choose a spot or tap other flowers.")
                : L("Нажмите на цветы на карте, чтобы перенести их или убрать.", "Tap flowers on the map to move or remove them."), Paper);
            else if (kind == CampKind.Gate) Hint(L("Выберите место или нажмите на секцию забора для замены.",
                "Choose a spot or tap a fence section to replace it."), Paper);
            else Hint(L("Укажите место на земле. Для обзора используйте два пальца.",
                "Tap the ground. Use two fingers to pan and zoom."), Paper);
            Draw();
        }

        void Draw()
        {
            render(draft.Underneath, draft.preview, draft.Error == null);
            UpdateCursor();
        }

        void Apply()
        {
            if (!draft.Apply()) return;
            ResetTool();
        }

        void Rotate()
        {
            if (hasPoint && moving == null && tool == CampKind.Fence && (to - from).sqrMagnitude >= .25f)
            {
                var delta = to - from;
                to = from + new Vector2(-delta.y, delta.x);
            }
            turn = (turn + 1) % (tool == CampKind.Flowers ? CampLayout.FlowerNames.Length : 4);
            Preview();
        }

        void Light()
        {
            mode = (mode + 1) % 3;
            Preview();
        }

        void Remove()
        {
            if (moving == null) return;
            if (draft.Remove(moving.id)) ResetTool();
            else
            {
                var reason = draft.Error;
                Preview();
                Hint(reason, denied);
            }
        }

        void Undo()
        {
            draft.Undo();
            ResetTool();
        }

        void Redo()
        {
            draft.Redo();
            ResetTool();
        }

        void Save()
        {
            if (closed || busy || tool.HasValue) return;
            var error = ground.Validate(draft.Plan, current, L);
            if (error != null) { Hint(error, denied); return; }
            busy = true;
            if (commit(draft.Plan, draft.Cost)) Finish(draft.Plan);
            else
            {
                busy = false;
                Hint(L("Не удалось сохранить. Проверьте баланс и место.", "Could not save. Check funds and space."), denied);
            }
        }

        public void Cancel()
        {
            if (!closed && !busy) Finish(current);
        }

        void Finish(CampLayout result)
        {
            closed = true;
            Canvas.preWillRenderCanvases -= Resize;
            camera.orthographicSize = originalSize;
            camera.transform.position = originalPosition;
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
            draft.Discard();
            render(result, draft.preview, true);
            exit();
        }
    }
}
#endif
