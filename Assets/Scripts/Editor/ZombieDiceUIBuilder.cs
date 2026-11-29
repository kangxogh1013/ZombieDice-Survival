using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ZombieDice.EditorTools
{
    /// <summary>
    /// v3 UI: 타이틀 / 일시정지 / 설정 / 체력 막대 / 신체 도식 / 조준점 / 피격 화면 / 아이콘 인벤토리 / 선택지 버튼 / 결과 버튼
    /// + 연출 시스템(사운드, 이펙트, 저장, 커서, 후처리, EventSystem) 배치.
    /// 해상도 대응: Canvas Scaler 1920x1080, Match 0.5. 화면 가장자리 요소는 해당 모서리에 앵커를 둔다.
    /// </summary>
    public partial class ZombieDiceSetupWindow
    {
        private static readonly Color PanelDark = new Color(0.06f, 0.06f, 0.07f, 0.92f);

        #region 시스템

        private SaveSystem BuildSystemsV3(GameObject systems, PlayerContext ctx)
        {
            var audioGO = new GameObject("Audio");
            audioGO.transform.SetParent(systems.transform, false);
            var audio = audioGO.AddComponent<AudioService>();
            Edit(audio, so => Set(so, "library", db.audioLibrary));
            var music = audioGO.AddComponent<MusicDirector>();
            Edit(music, so =>
            {
                Set(so, "library", db.audioLibrary);
                Set(so, "player", ctx);
            });

            var fxGO = new GameObject("Effects");
            fxGO.transform.SetParent(systems.transform, false);
            var fx = fxGO.AddComponent<EffectsService>();
            Edit(fx, so =>
            {
                Set(so, "additive", db.fxAdditive);
                Set(so, "alpha", db.fxAlpha);
                Set(so, "bloodDecal", db.bloodDecal);
            });

            var save = systems.AddComponent<SaveSystem>();
            Edit(save, so =>
            {
                Set(so, "database", db.gameDatabase);
                Set(so, "player", ctx);
                Set(so, "session", session);
                Set(so, "pickupPrefab", db.pickupPrefab);
            });

            var cursor = systems.AddComponent<CursorController>();
            Edit(cursor, so =>
            {
                Set(so, "player", ctx);
                Set(so, "session", session);
            });

            BuildPostProcessing(ctx.GetComponentInChildren<Camera>());

            // 마우스 UI 입력 (New Input System)
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            return save;
        }

        #endregion

        #region UI 헬퍼

        private static RectTransform RectChild(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image SpriteImage(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color, bool sliced = false)
        {
            var img = Panel(parent, name, anchor, anchor, pivot, pos, size, color);
            img.sprite = sprite;
            if (sliced && sprite != null) img.type = Image.Type.Sliced;
            img.preserveAspect = !sliced;
            return img;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private Button MakeButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize = 30f)
        {
            var img = Panel(parent, name, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size, Color.white);
            img.sprite = UISprite("UI_Button");
            if (img.sprite != null) img.type = Image.Type.Sliced;
            else img.color = new Color(0.25f, 0.12f, 0.1f, 0.95f);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor = Color.white;
            c.highlightedColor = new Color(1f, 0.78f, 0.6f);
            c.pressedColor = new Color(0.7f, 0.45f, 0.35f);
            c.selectedColor = Color.white;
            c.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
            btn.colors = c;
            var txt = MakeText(img.transform, "Label", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, fontSize, TextAlignmentOptions.Center, label);
            Stretch(txt.rectTransform);
            txt.margin = new Vector4(16f, 0f, 16f, 0f);
            img.gameObject.AddComponent<UIClickSound>();
            return btn;
        }

        private Slider MakeSlider(Transform parent, string name, Vector2 pos, float min, float max)
        {
            var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(380f, 26f);
            var s = go.GetComponent<Slider>();
            s.minValue = min;
            s.maxValue = max;
            var bg = go.transform.Find("Background")?.GetComponent<Image>();
            if (bg != null) bg.color = new Color(0.15f, 0.15f, 0.17f);
            var fill = go.transform.Find("Fill Area/Fill")?.GetComponent<Image>();
            if (fill != null) fill.color = new Color(0.75f, 0.2f, 0.15f);
            var handle = go.transform.Find("Handle Slide Area/Handle")?.GetComponent<Image>();
            if (handle != null) handle.color = new Color(0.95f, 0.9f, 0.85f);
            return s;
        }

        private Toggle MakeToggle(Transform parent, string name, string label, Vector2 pos)
        {
            var go = DefaultControls.CreateToggle(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(380f, 34f);
            var bgT = go.transform.Find("Background");
            if (bgT != null)
            {
                ((RectTransform)bgT).sizeDelta = new Vector2(30f, 30f);
                bgT.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.22f);
            }
            var check = go.transform.Find("Background/Checkmark")?.GetComponent<Image>();
            if (check != null) check.color = new Color(0.9f, 0.3f, 0.2f);

            // 기본 Label(레거시 Text)을 TMP 로 교체
            var labelT = go.transform.Find("Label");
            if (labelT != null)
            {
                var legacy = labelT.GetComponent<Text>();
                if (legacy != null) DestroyImmediate(legacy);
                var tmp = labelT.gameObject.AddComponent<TextMeshProUGUI>();
                if (koreanFont != null) tmp.font = koreanFont;
                tmp.text = label;
                tmp.fontSize = 26f;
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.raycastTarget = false;
                var lrt = (RectTransform)labelT;
                lrt.offsetMin = new Vector2(44f, 0f);
            }
            return go.GetComponent<Toggle>();
        }

        // HUDBars.Bar 직렬화 필드 채우기
        private static void SetBar(SerializedObject so, string field, Image fill, Image trail, TMP_Text label)
        {
            var p = so.FindProperty(field);
            Rel(p, "fill", fill);
            Rel(p, "trail", trail);
            Rel(p, "label", label);
        }

        #endregion

        private void BuildMenusAndHud(GameObject canvasGO, PlayerContext player, CharacterCreation creation, SaveSystem save)
        {
            var t = canvasGO.transform;
            var center = new Vector2(0.5f, 0.5f);
            // 마우스 클릭 판정 (없으면 버튼이 눌리지 않는다)
            if (canvasGO.GetComponent<GraphicRaycaster>() == null) canvasGO.AddComponent<GraphicRaycaster>();

            #region 피격 / 감염 화면 (HUD 글자보다 아래)

            var dmg = Panel(t, "DamageOverlay", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0f));
            dmg.sprite = UISprite("Overlay_Damage");
            dmg.transform.SetSiblingIndex(1);
            var inf = Panel(t, "InfectionOverlay", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero, new Color(0.3f, 0.9f, 0.2f, 0f));
            inf.sprite = UISprite("Overlay_Vignette");
            inf.transform.SetSiblingIndex(2);

            #endregion

            #region 조준점

            var ch = RectChild(t, "Crosshair", center, center, center, Vector2.zero, new Vector2(120f, 120f));
            var chGroup = ch.gameObject.AddComponent<CanvasGroup>();
            chGroup.blocksRaycasts = false;
            SpriteImage(ch, "Dot", UISprite("Crosshair_Dot"), center, center, Vector2.zero, new Vector2(8f, 8f), Color.white);
            var lines = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var img = SpriteImage(ch, "Line" + i, UISprite("Crosshair_Line"), center, center, Vector2.zero, new Vector2(4f, 14f), Color.white);
                if (i >= 2) img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                lines[i] = img.rectTransform;
            }
            var hit = SpriteImage(ch, "HitMarker", UISprite("Crosshair_Hit"), center, center, Vector2.zero, new Vector2(42f, 42f), new Color(1f, 1f, 1f, 0f));
            var crosshair = canvasGO.AddComponent<CrosshairUI>();
            Edit(crosshair, so =>
            {
                Set(so, "player", player);
                Set(so, "group", chGroup);
                Set(so, "hitMarker", hit);
                SetList(so, "lines", 4, (el, i) => SetProp(el, lines[i], "lines"));
            });

            #endregion

            #region 체력 / 스태미나 / 배고픔 / 경험치 막대 (좌하단)

            var barsBG = SpriteImage(t, "BarsPanel", UISprite("UI_Panel"), Vector2.zero, Vector2.zero, new Vector2(20f, 20f), new Vector2(650f, 160f), new Color(1f, 1f, 1f, 0.85f), true);
            string[] icons = { "Ico_Health", "Ico_Stamina", "Ico_Hunger", "Ico_Xp" };
            var fills = new Image[4];
            var trails = new Image[4];
            var labels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                float y = -18f - i * 34f;
                var tl = new Vector2(0f, 1f);
                SpriteImage(barsBG.transform, "Icon" + i, UISprite(icons[i]), tl, new Vector2(0f, 1f), new Vector2(14f, y), new Vector2(28f, 28f), Color.white);
                var back = SpriteImage(barsBG.transform, "BarBack" + i, UISprite("UI_BarBack"), tl, new Vector2(0f, 1f), new Vector2(54f, y - 4f), new Vector2(480f, 20f), Color.white, true);
                trails[i] = SpriteImage(back.transform, "Trail", UISprite("UI_BarFill"), center, center, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.45f));
                fills[i] = SpriteImage(back.transform, "Fill", UISprite("UI_BarFill"), center, center, Vector2.zero, Vector2.zero, Color.red);
                foreach (var img in new[] { trails[i], fills[i] })
                {
                    Stretch(img.rectTransform);
                    img.type = Image.Type.Filled;
                    img.fillMethod = Image.FillMethod.Horizontal;
                    img.preserveAspect = false;
                }
                labels[i] = MakeText(barsBG.transform, "Value" + i, tl, new Vector2(0f, 1f), new Vector2(544f, y + 2f), new Vector2(100f, 30f), 22f, TextAlignmentOptions.Left);
            }
            var bars = canvasGO.AddComponent<HUDBars>();
            Edit(bars, so =>
            {
                Set(so, "player", player);
                SetBar(so, "health", fills[0], trails[0], labels[0]);
                SetBar(so, "stamina", fills[1], trails[1], labels[1]);
                SetBar(so, "hunger", fills[2], trails[2], labels[2]);
                SetBar(so, "xp", fills[3], trails[3], labels[3]);
            });

            #endregion

            #region 신체 도식

            var bodyBG = SpriteImage(t, "BodyPanel", UISprite("UI_Panel"), Vector2.zero, Vector2.zero, new Vector2(20f, 190f), new Vector2(120f, 240f), new Color(1f, 1f, 1f, 0.85f), true);
            string[] partNames = { "Head", "Torso", "LeftArm", "RightArm", "LeftLeg", "RightLeg" };
            var partImgs = new Image[6];
            var marks = new Image[6];
            // 도식 스프라이트(256x512) 기준 부위 중심 -> 패널 좌표
            Vector2[] centers = { new Vector2(128, 47), new Vector2(128, 177), new Vector2(205, 183), new Vector2(51, 183), new Vector2(151, 384), new Vector2(104, 384) };
            var area = RectChild(bodyBG.transform, "Figure", center, center, center, new Vector2(0f, -4f), new Vector2(100f, 200f));
            for (int i = 0; i < 6; i++)
            {
                partImgs[i] = SpriteImage(area, partNames[i], UISprite("Body_" + partNames[i]), center, center, Vector2.zero, Vector2.zero, Color.green);
                Stretch(partImgs[i].rectTransform);
            }
            var outline = SpriteImage(area, "Outline", UISprite("Body_Outline"), center, center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.8f));
            Stretch(outline.rectTransform);
            for (int i = 0; i < 6; i++)
            {
                Vector2 p = new Vector2(centers[i].x / 256f * 100f, -centers[i].y / 512f * 200f);
                marks[i] = SpriteImage(area, "Bite" + i, UISprite("Mark_Bite"), new Vector2(0f, 1f), center, p, new Vector2(24f, 24f), new Color(0.6f, 1f, 0.3f));
                marks[i].enabled = false;
            }
            var bodyUI = canvasGO.AddComponent<BodyDiagramUI>();
            Edit(bodyUI, so =>
            {
                Set(so, "player", player);
                SetList(so, "parts", 6, (el, i) => SetProp(el, partImgs[i], "parts"));
                SetList(so, "biteMarks", 6, (el, i) => SetProp(el, marks[i], "biteMarks"));
            });

            #endregion

            #region 주사위 그림

            var dicePanel = t.Find("DicePopup");
            var diceUI = canvasGO.GetComponent<DicePopupUI>();
            if (dicePanel != null && diceUI != null)
            {
                dicePanel.GetComponent<Image>().sprite = UISprite("UI_Panel");
                dicePanel.GetComponent<Image>().type = Image.Type.Sliced;
                var face = SpriteImage(dicePanel, "DiceFace", UISprite("Dice_6"), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(95f, 0f), new Vector2(130f, 130f), Color.white);
                Edit(diceUI, so =>
                {
                    Set(so, "faceImage", face);
                    SetList(so, "faceSprites", 6, (el, i) => SetProp(el, UISprite("Dice_" + (i + 1)), "faceSprites"));
                });
            }

            #endregion

            #region 선택지 버튼

            var choicePanel = t.Find("ChoicePanel");
            var choiceUI = canvasGO.GetComponent<ChoicePromptUI>();
            if (choicePanel != null && choiceUI != null)
            {
                choicePanel.GetComponent<Image>().sprite = UISprite("UI_Panel");
                choicePanel.GetComponent<Image>().type = Image.Type.Sliced;
                var container = RectChild(choicePanel, "OptionButtons", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(1040f, 490f));
                var layout = container.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.spacing = 4f;
                layout.childControlWidth = true;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                var template = MakeButton(container, "OptionTemplate", "1. 선택지", center, Vector2.zero, new Vector2(1040f, 44f), 24f);
                var lbl = template.GetComponentInChildren<TMP_Text>();
                lbl.alignment = TextAlignmentOptions.MidlineLeft;
                Edit(choiceUI, so =>
                {
                    Set(so, "optionsContainer", container);
                    Set(so, "optionButtonTemplate", template);
                });
            }

            #endregion

            #region 아이콘 인벤토리

            var invPanel = t.Find("InventoryPanel");
            var invUI = canvasGO.GetComponent<InventoryUI>();
            if (invPanel != null && invUI != null)
            {
                invPanel.GetComponent<Image>().sprite = UISprite("UI_Panel");
                invPanel.GetComponent<Image>().type = Image.Type.Sliced;
                var tl = new Vector2(0f, 1f);
                var grid = RectChild(invPanel, "Grid", tl, tl, tl, new Vector2(30f, -125f), new Vector2(620f, 620f));
                var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
                gl.cellSize = new Vector2(114f, 114f);
                gl.spacing = new Vector2(8f, 8f);
                gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gl.constraintCount = 5;

                // 칸 템플릿
                var slotBG = SpriteImage(grid, "SlotTemplate", UISprite("UI_Slot"), tl, tl, Vector2.zero, new Vector2(114f, 114f), Color.white, true);
                slotBG.raycastTarget = true;
                var icon = SpriteImage(slotBG.transform, "Icon", null, center, center, Vector2.zero, new Vector2(92f, 92f), Color.white);
                var count = MakeText(slotBG.transform, "Count", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 4f), new Vector2(80f, 30f), 24f, TextAlignmentOptions.BottomRight);
                count.fontStyle = FontStyles.Bold;
                var nameT = MakeText(slotBG.transform, "Name", center, center, Vector2.zero, new Vector2(104f, 100f), 18f, TextAlignmentOptions.Center);
                var equipped = MakeText(slotBG.transform, "Equipped", tl, tl, new Vector2(6f, -4f), new Vector2(60f, 24f), 18f, TextAlignmentOptions.TopLeft, "장착");
                equipped.color = new Color(1f, 0.85f, 0.3f);
                var slot = slotBG.gameObject.AddComponent<InventorySlotUI>();
                Edit(slot, so =>
                {
                    Set(so, "background", slotBG);
                    Set(so, "icon", icon);
                    Set(so, "countText", count);
                    Set(so, "nameText", nameT);
                    Set(so, "equippedMark", equipped.gameObject);
                    Set(so, "normalSprite", UISprite("UI_Slot"));
                    Set(so, "selectedSprite", UISprite("UI_SlotSelected"));
                });

                var detailIcon = SpriteImage(invPanel, "DetailIcon", null, tl, tl, new Vector2(680f, -30f), new Vector2(150f, 150f), Color.white);
                var use = MakeButton(invPanel, "UseButton", "사용", tl, new Vector2(785f, -705f), new Vector2(200f, 60f), 28f);
                var drop = MakeButton(invPanel, "DropButton", "버리기", tl, new Vector2(1005f, -705f), new Vector2(200f, 60f), 28f);
                Edit(invUI, so =>
                {
                    Set(so, "grid", grid);
                    Set(so, "slotTemplate", slot);
                    Set(so, "detailIcon", detailIcon);
                    Set(so, "useButton", use);
                    Set(so, "dropButton", drop);
                    Set(so, "useButtonLabel", use.GetComponentInChildren<TMP_Text>());
                });
            }

            #endregion

            #region 사망 연출 + 결과 버튼

            var resPanel = t.Find("ResultsPanel");
            var fade = Panel(t, "FadeOverlay", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            var deathText = MakeText(t, "DeathText", center, center, Vector2.zero, new Vector2(1200f, 220f), 140f, TextAlignmentOptions.Center, "사망");
            deathText.fontStyle = FontStyles.Bold;
            if (resPanel != null)
            {
                int idx = resPanel.GetSiblingIndex();
                fade.transform.SetSiblingIndex(idx);
                deathText.transform.SetSiblingIndex(idx + 1);
            }
            var overlay = canvasGO.AddComponent<DamageOverlayUI>();
            Edit(overlay, so =>
            {
                Set(so, "player", player);
                Set(so, "damage", dmg);
                Set(so, "infection", inf);
                Set(so, "fade", fade);
                Set(so, "deathText", deathText);
            });

            var resUI = canvasGO.GetComponent<ResultsUI>();
            if (resPanel != null && resUI != null)
            {
                var retry = MakeButton(resPanel, "RetryButton", "다시 하기 [R]", center, new Vector2(-340f, -400f), new Vector2(300f, 70f));
                var toTitle = MakeButton(resPanel, "TitleButton", "타이틀로", center, new Vector2(0f, -400f), new Vector2(300f, 70f));
                var load = MakeButton(resPanel, "LoadButton", "저장 불러오기", center, new Vector2(340f, -400f), new Vector2(300f, 70f));
                Edit(resUI, so =>
                {
                    Set(so, "retryButton", retry);
                    Set(so, "titleButton", toTitle);
                    Set(so, "loadButton", load);
                });
            }

            #endregion

            #region 일시정지

            var pauseRoot = Panel(t, "PausePanel", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            pauseRoot.raycastTarget = true;
            var pauseBox = SpriteImage(pauseRoot.transform, "Box", UISprite("UI_Panel"), center, center, Vector2.zero, new Vector2(640f, 760f), Color.white, true);
            MakeText(pauseBox.transform, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(600f, 70f), 52f, TextAlignmentOptions.Center, "일시정지");
            var pauseInfo = MakeText(pauseBox.transform, "Info", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -105f), new Vector2(600f, 80f), 22f, TextAlignmentOptions.Center);
            pauseInfo.color = new Color(0.8f, 0.8f, 0.8f);
            string[] pauseLabels = { "계속하기", "저장하기", "불러오기", "설정", "타이틀로", "게임 종료" };
            var pauseButtons = new Button[pauseLabels.Length];
            for (int i = 0; i < pauseLabels.Length; i++)
                pauseButtons[i] = MakeButton(pauseBox.transform, "Btn_" + i, pauseLabels[i], new Vector2(0.5f, 1f), new Vector2(0f, -240f - i * 82f), new Vector2(420f, 68f));
            var pause = canvasGO.AddComponent<PauseMenuUI>();

            #endregion

            #region 타이틀

            var titleRoot = SpriteImage(t, "TitleScreen", UISprite("Title_Background"), center, center, Vector2.zero, Vector2.zero, Color.white);
            Stretch(titleRoot.rectTransform);
            titleRoot.preserveAspect = false;
            titleRoot.raycastTarget = true;
            var titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
            var shade = Panel(titleRoot.transform, "Shade", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.35f));
            shade.raycastTarget = false;
            var title = MakeText(titleRoot.transform, "GameTitle", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120f, -120f), new Vector2(1200f, 150f), 120f, TextAlignmentOptions.TopLeft, "좀비 다이스");
            title.fontStyle = FontStyles.Bold;
            title.color = new Color(0.95f, 0.88f, 0.8f);
            var sub = MakeText(titleRoot.transform, "SubTitle", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -270f), new Vector2(1200f, 60f), 36f, TextAlignmentOptions.TopLeft, "주사위가 정하는 생존 - 대피소로 탈출하라");
            sub.color = new Color(0.85f, 0.4f, 0.3f);

            var mainPanel = RectChild(titleRoot.transform, "MainMenu", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, -80f), new Vector2(460f, 420f));
            var bNew = MakeButton(mainPanel, "NewGame", "새 게임", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(420f, 72f), 34f);
            var bCont = MakeButton(mainPanel, "Continue", "이어하기", new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(420f, 72f), 34f);
            var contInfo = MakeText(mainPanel, "ContinueInfo", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(420f, 30f), 18f, TextAlignmentOptions.Center);
            contInfo.color = new Color(0.75f, 0.75f, 0.75f);
            var bSet = MakeButton(mainPanel, "Settings", "설정", new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(420f, 72f), 34f);
            var bQuit = MakeButton(mainPanel, "Quit", "종료", new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(420f, 72f), 34f);

            var diffPanel = RectChild(titleRoot.transform, "DifficultyMenu", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, -80f), new Vector2(900f, 460f));
            MakeText(diffPanel, "Head", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(900f, 50f), 34f, TextAlignmentOptions.TopLeft, "난이도 선택");
            var levels = new[] { DifficultyLevel.Easy, DifficultyLevel.Normal, DifficultyLevel.Hard };
            var diffButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                diffButtons[i] = MakeButton(diffPanel, "Diff_" + levels[i], Difficulty.Korean(levels[i]), new Vector2(0f, 1f), new Vector2(210f, -100f - i * 95f), new Vector2(420f, 76f), 34f);
                var d = MakeText(diffPanel, "Desc_" + levels[i], new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(440f, -100f - i * 95f), new Vector2(460f, 76f), 20f, TextAlignmentOptions.MidlineLeft, Difficulty.Description(levels[i]));
                d.color = new Color(0.85f, 0.85f, 0.85f);
            }
            var bBack = MakeButton(diffPanel, "Back", "뒤로", new Vector2(0f, 1f), new Vector2(110f, -390f), new Vector2(200f, 60f), 28f);
            MakeText(titleRoot.transform, "Version", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 20f), new Vector2(600f, 40f), 20f, TextAlignmentOptions.BottomRight,
                "v3 - 마우스로 메뉴 선택 / 게임 중 [Esc] 메뉴").color = new Color(1f, 1f, 1f, 0.6f);

            var titleUI = canvasGO.AddComponent<TitleMenuUI>();

            #endregion

            #region 설정 (가장 위)

            var setRoot = Panel(t, "SettingsPanel", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            setRoot.raycastTarget = true;
            var setBox = SpriteImage(setRoot.transform, "Box", UISprite("UI_Panel"), center, center, Vector2.zero, new Vector2(900f, 780f), Color.white, true);
            MakeText(setBox.transform, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(800f, 70f), 50f, TextAlignmentOptions.Center, "설정");
            string[] rowNames = { "Sensitivity", "Master", "Music", "Sfx", "Fov" };
            var rowLabels = new TMP_Text[5];
            var sliders = new Slider[5];
            float[,] ranges = { { 0.2f, 3f }, { 0f, 1f }, { 0f, 1f }, { 0f, 1f }, { 60f, 95f } };
            for (int i = 0; i < 5; i++)
            {
                float y = -150f - i * 80f;
                rowLabels[i] = MakeText(setBox.transform, "Label_" + rowNames[i], new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(-20f, y), new Vector2(360f, 40f), 26f, TextAlignmentOptions.MidlineRight);
                sliders[i] = MakeSlider(setBox.transform, "Slider_" + rowNames[i], new Vector2(10f, y), ranges[i, 0], ranges[i, 1]);
            }
            var tShake = MakeToggle(setBox.transform, "Toggle_Shake", "화면 흔들림", new Vector2(-180f, -560f));
            var tBob = MakeToggle(setBox.transform, "Toggle_Bob", "머리 흔들림", new Vector2(120f, -560f));
            var close = MakeButton(setBox.transform, "Close", "닫기", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(300f, 70f));
            var settings = canvasGO.AddComponent<SettingsUI>();
            Edit(settings, so =>
            {
                Set(so, "panel", setRoot.gameObject);
                Set(so, "sensitivity", sliders[0]);
                Set(so, "masterVolume", sliders[1]);
                Set(so, "musicVolume", sliders[2]);
                Set(so, "sfxVolume", sliders[3]);
                Set(so, "fov", sliders[4]);
                Set(so, "sensitivityLabel", rowLabels[0]);
                Set(so, "masterLabel", rowLabels[1]);
                Set(so, "musicLabel", rowLabels[2]);
                Set(so, "sfxLabel", rowLabels[3]);
                Set(so, "fovLabel", rowLabels[4]);
                Set(so, "screenShake", tShake);
                Set(so, "headBob", tBob);
                Set(so, "closeButton", close);
            });

            #endregion

            // 참조 연결
            Edit(titleUI, so =>
            {
                Set(so, "player", player);
                Set(so, "settings", settings);
                Set(so, "root", titleGroup);
                Set(so, "mainPanel", mainPanel.gameObject);
                Set(so, "difficultyPanel", diffPanel.gameObject);
                Set(so, "continueInfo", contInfo);
                Set(so, "newGameButton", bNew);
                Set(so, "continueButton", bCont);
                Set(so, "settingsButton", bSet);
                Set(so, "quitButton", bQuit);
                Set(so, "easyButton", diffButtons[0]);
                Set(so, "normalButton", diffButtons[1]);
                Set(so, "hardButton", diffButtons[2]);
                Set(so, "backButton", bBack);
            });
            Edit(pause, so =>
            {
                Set(so, "player", player);
                Set(so, "session", session);
                Set(so, "saveSystem", save);
                Set(so, "settings", settings);
                Set(so, "title", titleUI);
                Set(so, "panel", pauseRoot.gameObject);
                Set(so, "infoText", pauseInfo);
                Set(so, "resumeButton", pauseButtons[0]);
                Set(so, "saveButton", pauseButtons[1]);
                Set(so, "loadButton", pauseButtons[2]);
                Set(so, "settingsButton", pauseButtons[3]);
                Set(so, "titleButton", pauseButtons[4]);
                Set(so, "quitButton", pauseButtons[5]);
            });
            Edit(creation, so => Set(so, "titleMenu", titleUI));

            pauseRoot.gameObject.SetActive(false);
            setRoot.gameObject.SetActive(false);
            diffPanel.gameObject.SetActive(false);
        }
    }
}
