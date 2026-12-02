using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Chat bot tab: kid asks a question, Droppy answers from the JSON data file
    // (questions/answers + keywords). Also answers "how does the game work?".
    public class ChatbotController : MonoBehaviour
    {
        RectTransform _scrollContent;
        ScrollRect _scroll;
        RectTransform _headRt, _frameRt, _closeRt, _scrollRt;
        float _lastW = -1f, _lastH = -1f;
        const float HeadPxW = 1280f, HeadPxH = 156f;   // chat_header.png size (v9: transparent padding cropped)
        const float HeadSquash = 0.72f;                 // header drawn shorter than the sprite ratio (kept from v9/v10 sizing)

        // v11: match the reference mockup - header spans the frame's top width, the frame gets thin even margins
        // and tucks its top edge under the header's baked blue bar; scroll starts just below that bar.
        void LayoutHeader()
        {
            if (_headRt == null) return;
            var r = ((RectTransform)transform).rect;
            if (Mathf.Approximately(r.width, _lastW) && Mathf.Approximately(r.height, _lastH)) return;
            _lastW = r.width; _lastH = r.height;
            float hw = r.width * 0.975f;   // frame top width (thin side margins like the mockup)
            float hh = Mathf.Min(hw * HeadPxH / HeadPxW * HeadSquash, r.height * 0.19f);
            _headRt.anchorMin = new Vector2(0.5f, 1f); _headRt.anchorMax = new Vector2(0.5f, 1f);
            _headRt.pivot = new Vector2(0.5f, 1f);
            _headRt.sizeDelta = new Vector2(hw, hh); _headRt.anchoredPosition = Vector2.zero;
            var hi = _headRt.GetComponent<Image>(); if (hi != null) hi.preserveAspect = false;   // intentional squash
            // frame: thin even margins around, top edge tucked under the baked bar (bar starts ~64% down the sprite)
            float bodyTop = hh * 0.64f;
            _frameRt.anchorMin = Vector2.zero; _frameRt.anchorMax = Vector2.one;
            _frameRt.offsetMin = new Vector2(r.width * 0.01f, r.height * 0.03f);
            _frameRt.offsetMax = new Vector2(-r.width * 0.015f, -bodyTop);
            // scroll: inside the frame, starting just below the header bar's bottom edge
            _scrollRt.anchorMin = new Vector2(0.045f, 0.21f); _scrollRt.anchorMax = new Vector2(0.955f, 1f);
            _scrollRt.offsetMin = Vector2.zero; _scrollRt.offsetMax = new Vector2(0, -(hh + 8f));
            // red X baked at x 1165..1260 / y 56..150 of the 1280x156 sprite (after the v9 top crop)
            float x0 = (1165f / HeadPxW - 0.5f) * hw, x1 = (1260f / HeadPxW - 0.5f) * hw;
            float y0 = 56f / HeadPxH * hh, y1 = 150f / HeadPxH * hh;
            _closeRt.anchorMin = new Vector2(0.5f, 1f); _closeRt.anchorMax = new Vector2(0.5f, 1f);
            _closeRt.pivot = new Vector2(0.5f, 1f);
            _closeRt.sizeDelta = new Vector2(x1 - x0, y1 - y0);
            _closeRt.anchoredPosition = new Vector2((x0 + x1) * 0.5f, -y0);
        }
        InputField _input;
        Text _inView;            // what the user SEES in the input box (shaped RTL copy of the typed text)
        RectTransform _caret;    // our own blinking caret (the built-in one cannot follow RTL text)
        Font _chatFont;          // clear Arabic font for the chat (Resources/Fonts/chat_arabic), falls back to the game font
        string _lastShown = null;
        List<ChatQA> _qa;
        Sprite _sFrame, _sBotBubble, _sUserBubble, _sAvatar;
        // set by MainMenuController: what the red X in the header does (go back home)
        public System.Action OnClose;

        void Start()
        {
            _qa = GameData.LoadChat();
            _chatFont = Resources.Load<Font>("Fonts/chat_arabic");
            if (_chatFont == null) _chatFont = UIFactory.GetFont();
            var root = (RectTransform)transform;

            // ---- look from the mockup (sprites in Resources/Art/chatBot_tab, optional: falls back to flat colours) ----
            const string P = "Art/chatBot_tab/";
            _sFrame = Resources.Load<Sprite>(P + "chat_frame");
            _sBotBubble = Resources.Load<Sprite>(P + "bubble_bot");
            _sUserBubble = Resources.Load<Sprite>(P + "bubble_user");
            _sAvatar = Resources.Load<Sprite>(P + "bot_avatar");
            var sHeader = Resources.Load<Sprite>(P + "chat_header");
            var sInput = Resources.Load<Sprite>(P + "input_field");
            var sSend = Resources.Load<Sprite>(P + "btn_send");

            // frame body (below the header)
            var frameRt = UIFactory.Place(root, "Frame", 0.01f, 0.03f, 0.985f, 0.79f);
            var frameImg = frameRt.gameObject.AddComponent<Image>();
            frameImg.raycastTarget = false;
            if (_sFrame != null) { frameImg.sprite = _sFrame; frameImg.type = Image.Type.Sliced; }
            else { frameImg.sprite = UIFactory.WhiteSprite(); frameImg.color = new Color(0.9f, 0.97f, 1f, 0.92f); }

            // header strip: mascot + title + close button (all in the picture)
            var headRt = UIFactory.Place(root, "Head", 0f, 0.783f, 1f, 1f);
            _headRt = headRt; _frameRt = frameRt;
            var headImg = headRt.gameObject.AddComponent<Image>();
            headImg.raycastTarget = false;
            if (sHeader != null) headImg.sprite = sHeader;
            else
            {
                headImg.sprite = UIFactory.WhiteSprite(); headImg.color = new Color(0, 0, 0, 0);
                var head = UIFactory.Label(headRt, "t", "الشات بوت 💬", 40, new Color(0.0f, 0.36f, 0.73f));
                head.fontStyle = FontStyle.Bold;
            }
            // invisible close button over the red X of the header picture
            var closeRt = UIFactory.Place(root, "Close", 0.905f, 0.80f, 0.99f, 0.97f);
            _closeRt = closeRt;
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = UIFactory.WhiteSprite(); closeImg.color = new Color(1, 1, 1, 0.01f);
            var closeBtn = closeRt.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg; closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(() => { if (OnClose != null) OnClose(); });

            // scroll area
            var scrollRt = UIFactory.Place(root, "Scroll", 0.045f, 0.21f, 0.955f, 0.77f);
            _scrollRt = scrollRt;
            _scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            var viewport = UIFactory.Root(scrollRt, "Viewport");
            var mask = viewport.gameObject.AddComponent<Image>();
            mask.sprite = UIFactory.WhiteSprite(); mask.color = new Color(1, 1, 1, 0.01f);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _scrollContent = UIFactory.Sub(viewport, "Content", new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, 0), new Vector2(-10, 0));
            var vlg = _scrollContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.spacing = 12; vlg.padding = new RectOffset(10, 10, 10, 10);
            var csf = _scrollContent.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.content = _scrollContent; _scroll.viewport = viewport;
            _scroll.horizontal = false;

            // input row (send button on the left, white input box on the right, like the mockup)
            var inputRt = UIFactory.Place(root, "Input", 0.30f, 0.07f, 0.96f, 0.185f);
            var inImg = inputRt.gameObject.AddComponent<Image>();
            inImg.type = Image.Type.Sliced;
            if (sInput != null) inImg.sprite = sInput; else { inImg.sprite = UIFactory.WhiteSprite(); inImg.color = Color.white; }
            // Legacy InputField cannot shape/reverse Arabic while typing. So the real field keeps the raw text
            // but is drawn invisible; a second Text on top shows ArabicText.Fix(raw) live (shaped + RTL).
            var clip = UIFactory.Place(inputRt, "clip", 0f, 0f, 1f, 1f);
            ((RectTransform)clip).offsetMin = new Vector2(30, 0);
            ((RectTransform)clip).offsetMax = new Vector2(-30, 0);
            clip.gameObject.AddComponent<RectMask2D>();
            _input = inputRt.gameObject.AddComponent<InputField>();
            var txt = UIFactory.Label(clip, "raw", "", 30, new Color(0, 0, 0, 0), TextAnchor.MiddleRight);
            txt.raycastTarget = false; txt.font = _chatFont;
            _inView = UIFactory.Label(clip, "view", "", 30, new Color(0.1f, 0.2f, 0.35f), TextAnchor.MiddleRight);
            _inView.raycastTarget = false; _inView.font = _chatFont;
            _inView.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = UIFactory.Label(clip, "ph", "اكتب رسالتك هنا...", 30, new Color(0.6f, 0.65f, 0.7f), TextAnchor.MiddleRight);
            ph.raycastTarget = false; ph.font = _chatFont;
            var caretRt = UIFactory.Sub(clip, "caret", new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, Vector2.zero);
            caretRt.sizeDelta = new Vector2(3, 38); caretRt.pivot = new Vector2(1, 0.5f);
            var caretImg = caretRt.gameObject.AddComponent<Image>();
            caretImg.sprite = UIFactory.WhiteSprite(); caretImg.color = new Color(0.1f, 0.2f, 0.35f); caretImg.raycastTarget = false;
            _caret = caretRt;
            _input.targetGraphic = inImg;
            _input.textComponent = txt; _input.placeholder = ph;
            _input.lineType = InputField.LineType.SingleLine;
            _input.customCaretColor = true; _input.caretColor = new Color(0, 0, 0, 0);   // hide built-in caret
            _input.selectionColor = new Color(0, 0, 0, 0);
            _input.onValueChanged.AddListener(_ => RefreshInputView());
            _input.onSubmit.AddListener(_ => Ask());

            var sendRt = UIFactory.Place(root, "Send", 0.045f, 0.07f, 0.27f, 0.185f);
            if (sSend != null)
            {
                var sImg = sendRt.gameObject.AddComponent<Image>();
                sImg.sprite = sSend; sImg.preserveAspect = true;
                var sBtn = sendRt.gameObject.AddComponent<Button>();
                sBtn.targetGraphic = sImg;
                var cols = sBtn.colors; cols.pressedColor = new Color(0.8f, 0.8f, 0.8f); cols.fadeDuration = 0.06f; sBtn.colors = cols;
                sBtn.onClick.AddListener(Ask);
            }
            else
            {
                var sendB = UIFactory.MakeButton(sendRt, "b", "إرسال 📨", 30, new Color(0.2f, 0.75f, 0.35f), Color.white, Ask);
                sendB.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
            }

            BotSay("أهلاً! أنا دروبي 💧 اسألني أي سؤال عن المياه في مصر، أو عن طريقة اللعب!");
        }

        void Update()
        {
            LayoutHeader();
            if (_caret == null || _input == null) return;
            bool on = _input.isFocused && (Time.unscaledTime % 1f) < 0.6f;
            if (_caret.gameObject.activeSelf != on) _caret.gameObject.SetActive(on);
            if (on) RefreshInputView();
        }

        // shaped RTL copy of what was typed; caret sits at the left end of the Arabic text (where the next letter appears)
        void RefreshInputView()
        {
            if (_inView == null) return;
            string raw = _input.text ?? "";
            if (raw != _lastShown)
            {
                _lastShown = raw;
                _inView.text = ArabicText.Fix(raw);
            }
            float w = raw.Length == 0 ? 0f : _inView.preferredWidth;
            var clipRt = (RectTransform)_inView.transform.parent;
            float room = clipRt.rect.width;
            _caret.anchoredPosition = new Vector2(-Mathf.Min(w + 4f, Mathf.Max(0f, room - 4f)), 0);
        }

        void Ask()
        {
            string q = _input.text.Trim();
            if (string.IsNullOrEmpty(q)) return;
            _input.text = "";
            UserSay(q);
            BotSay(Answer(q));
            Canvas.ForceUpdateCanvases();
            _scroll.verticalNormalizedPosition = 0f;
            StartCoroutine(ScrollDown());
        }

        System.Collections.IEnumerator ScrollDown()
        {
            yield return null;   // let the layout settle, then jump to the newest message
            LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollContent);
            _scroll.verticalNormalizedPosition = 0f;
        }

        string Answer(string q)
        {
            // how to play (always available, even without data)
            if (q.Contains("اللعبة") || q.Contains("ألعب") || q.Contains("العب") || q.Contains("طريقة"))
                return "طريقة اللعب سهلة! اختار شخصيتك من تاب الشخصيات واضغط العب. هتنزل في مدينة فيها عطل بيهدر المياه. عداد الهدر بيزيد مع الوقت، ولو وصل 25 لتر بتخسر. اتبع الأسهم على الأرض للنقطة الحمراء على الخريطة المصغرة، ووصل للعطل بسرعة. هناك هيظهرلك 3 اختيارات، اختار الإصلاح الصح. كل ما تصلح أسرع تاخد نجوم أكتر! ⭐";

            // keyword matching against the JSON data
            ChatQA best = null; int bestScore = 0;
            foreach (var item in _qa)
            {
                int score = 0;
                if (!string.IsNullOrEmpty(item.question) && q.Contains(item.question)) score += 3;
                foreach (var k in item.keywords)
                    if (!string.IsNullOrEmpty(k) && q.Contains(k)) score += 2;
                if (score > bestScore) { bestScore = score; best = item; }
            }
            if (best != null && bestScore >= 2) return best.answer;

            return "سؤال حلو! بس مش لاقي إجابته عندي دلوقتي 😅 جرب تسألني عن: المياه العذبة، المياه المالحة، نهر النيل، ترشيد المياه، بحيرة ناصر، أو إزاي تلعب اللعبة.";
        }

        void UserSay(string msg) => AddBubble(msg, true);
        void BotSay(string msg) => AddBubble(msg, false);

        void AddBubble(string msg, bool user)
        {
            const int fontSize = 28;
            const float maxBubbleW = 700f;   // max bubble width (canvas units); longer text wraps to more lines
            // (height is measured from the real rendered text below, not guessed from the line count)
            // full-width row; the bubble is pinned to the right edge (user) or the left edge (bot)
            var row = new GameObject(user ? "UserRow" : "BotRow", typeof(RectTransform));
            var rowRt = (RectTransform)row.transform;
            rowRt.SetParent(_scrollContent, false);
            var le = row.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;

            float avatarW = (!user && _sAvatar != null) ? 72f : 0f;
            if (avatarW > 0f)
            {
                // avatar: far left, top of the row
                var avRt = UIFactory.Sub(rowRt, "avatar", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -avatarW), new Vector2(avatarW, 0));
                var avImg = avRt.gameObject.AddComponent<Image>();
                avImg.sprite = _sAvatar; avImg.preserveAspect = true; avImg.raycastTarget = false;
            }

            // Wrap the LOGICAL (unshaped) string into lines first, then shape each line ONCE with ArabicText.Fix
            // (Fix keeps the line breaks and reverses each line separately). v3 set the raw string straight on the
            // Text, skipping Fix entirely, so legacy Text drew isolated letters in reversed (logical) order.
            // Measure the REAL rendered text (after shaping/wrapping): if a line is still too wide for the screen,
            // wrap again with fewer chars per line. Text never wraps by itself (Overflow), so no double-wrap.
            float avail = _scrollContent.rect.width > 100f ? (_scrollContent.rect.width - 20f - avatarW - 8f) : maxBubbleW;
            float maxW = Mathf.Min(maxBubbleW, avail);
            const float padX = 24f, padY = 18f;
            var t = UIFactory.Label(rowRt, "t", "", fontSize, user && _sUserBubble != null ? Color.white : new Color(0.08f, 0.2f, 0.38f),
                TextAnchor.MiddleCenter);
            t.font = _chatFont; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.1f;
            int chars = 34;
            float textW = 0f, textH = 0f;
            for (int i = 0; i < 12; i++)
            {
                t.text = ArabicText.Fix(UIFactory.Wrap(msg, chars));
                textW = t.preferredWidth; textH = t.preferredHeight;
                if (textW + padX * 2 + 12f <= maxW || chars <= 8) break;
                chars = Mathf.Max(8, chars - 4);
            }
            float bw = Mathf.Clamp(textW + padX * 2 + 12f, 140f, maxW);
            float h = Mathf.Max(70f, textH + padY * 2 + 8f);
            if (avatarW > 0f) h = Mathf.Max(h, avatarW + 6f);
            // The Content layout has childControlHeight=false, so it IGNORES LayoutElement and uses the row's real
            // height (default 100). That is why the bubble was small/offset: set the real height on the row.
            le.preferredHeight = h; le.minHeight = h;
            rowRt.anchorMin = new Vector2(0f, 1f); rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.sizeDelta = new Vector2(0f, h);

            var bubble = UIFactory.Sub(rowRt, "b",
                new Vector2(user ? 1f : 0f, 0.5f), new Vector2(user ? 1f : 0f, 0.5f), Vector2.zero, Vector2.zero);
            bubble.pivot = new Vector2(user ? 1f : 0f, 0.5f);
            bubble.sizeDelta = new Vector2(bw, h);
            bubble.anchoredPosition = new Vector2(user ? 0f : (avatarW > 0f ? avatarW + 8f : 0f), 0f);
            var bsprite = user ? _sUserBubble : _sBotBubble;
            if (bsprite != null)
            {
                var bi = bubble.gameObject.AddComponent<Image>();
                bi.sprite = bsprite; bi.type = Image.Type.Sliced; bi.raycastTarget = false;
            }
            else
            {
                var bg = UIFactory.Panel(bubble, "bg", user ? new Color(0.55f, 0.85f, 1f) : Color.white);
                bg.GetComponent<Image>().raycastTarget = false;
            }
            // text goes inside the bubble (on top of the background)
            t.transform.SetParent(bubble, false);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(padX, padY); trt.offsetMax = new Vector2(-padX, -padY);
            t.alignment = TextAnchor.MiddleCenter;   // text block is exactly bubble minus padding, so centered = inside
        }
    }
}
