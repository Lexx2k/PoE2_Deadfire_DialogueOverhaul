using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Deadfire.DialogOverhaul
{
    // Runs after hanging indentation, before the shadow copies are generated.
    public sealed class InlineTextVisuals : BaseMeshEffect
    {
        private sealed class Hit { public Rect Bounds; public string Url; }
        private Text text;
        private Component source;
        private InlineDocument document;
        private readonly List<UIVertex> vertices = new List<UIVertex>();
        private readonly List<Hit> hits = new List<Hit>();
        private readonly Dictionary<int, Image> icons = new Dictionary<int, Image>();
        private readonly HashSet<int> positionedIcons = new HashSet<int>();
        private string hovered;
        private float hoverStart;
        private bool historical;
        private bool geometryLogged;
        private bool refreshIcons;
        public bool Tooltips = true;
        public bool UseLinkColors = true;
        public Sprite TooltipIcon(string url)
        {
            if (document != null) foreach (InlineSpan span in document.Spans)
                if (span.Url == url && span.Icon != null) return NativeInlineAssets.Icon(span.Icon, source);
            return null;
        }

        public void Init(Text target, Component template) { text = target; source = template; }
        public string Prepare(string value)
        {
            InlineTooltip.Hide(this); hovered = null;
            foreach (Image icon in icons.Values) if (icon != null) { icon.gameObject.SetActive(false); Destroy(icon.gameObject); }
            icons.Clear(); hits.Clear();
            historical = value.StartsWith("<color=#787878>");
            geometryLogged = false;
            document = InlineMarkup.Parse(value, delegate(string name) { return NativeInlineAssets.Icon(name, source) != null; }, markGlyphs: true);
            if (document.Spans.Count > 0) foreach (InlineSpan span in document.Spans) Debug.Log("[DeadfireDialog] Inline span: start=" + span.Start + "; length=" + span.Length + "; url=" + span.Url + "; word=" + document.Plain.Substring(span.Start, span.Length));
            foreach (var run in document.GlyphRuns)
            {
                InlineSpan span = run.Value;
                if (span.Icon == null) continue;
                GameObject go = new GameObject("Native inline " + span.Icon, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                Image image = go.GetComponent<Image>(); image.sprite = NativeInlineAssets.Icon(span.Icon, source); image.preserveAspect = false; image.raycastTarget = false;
                TranscriptFade fade = GetComponent<TranscriptFade>(); if (fade != null) go.AddComponent<TranscriptFade>().Viewport = fade.Viewport;
                RectTransform rect = image.rectTransform; rect.anchorMin = rect.anchorMax = text.rectTransform.pivot;
                // A closing reply can recreate historical text before its next
                // mesh rebuild. Never expose Image's default 100x100 rectangle.
                rect.sizeDelta = Vector2.zero;
                icons[run.Key] = image;
            }
            return document.Text;
        }
        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive() || document == null || document.GlyphRuns.Count == 0) return;
            vertices.Clear(); helper.GetUIVertexStream(vertices); hits.Clear();
            positionedIcons.Clear();
            int previousMarker = -1;
            InlineSpan span = null;
            Color color = text.color;
            for (int index = 0; index + 5 < vertices.Count; index += 6)
            {
                Color32 glyph = vertices[index].color;
                int marker = (glyph.r << 16) | (glyph.g << 8) | glyph.b;
                if (marker != previousMarker)
                {
                    previousMarker = marker;
                    if (document.GlyphRuns.TryGetValue(marker, out span)) color = RunColor(span);
                }
                if (span == null) continue;
                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (int j = 0; j < 6; j++)
                {
                    UIVertex vertex = vertices[index + j];
                    min = Vector2.Min(min, vertex.position);
                    max = Vector2.Max(max, vertex.position);
                    Color32 tint = color;
                    tint.a = span.Icon == null ? vertex.color.a : (byte)0;
                    vertex.color = tint;
                    vertices[index + j] = vertex;
                }
                Rect bounds = new Rect(min, max - min);
                if (bounds.width <= .1f || bounds.height <= .1f) continue;
                if (span.Icon != null)
                {
                    Image image;
                    if (!icons.TryGetValue(marker, out image) || image == null) continue;
                    bounds = PlaceIcon(image, bounds.center, color);
                    positionedIcons.Add(marker);
                }
                if (span.Url != null) hits.Add(new Hit { Bounds = bounds, Url = span.Url });
            }
            foreach (var icon in icons)
                if (icon.Value != null && !positionedIcons.Contains(icon.Key)) icon.Value.rectTransform.sizeDelta = Vector2.zero;
            helper.Clear(); helper.AddUIVertexTriangleStream(vertices);
            if (!geometryLogged) { geometryLogged = true; Debug.Log("[DeadfireDialog] Inline geometry: quads=" + (vertices.Count / 6) + "; hit cells=" + hits.Count + "; icons=" + positionedIcons.Count); }
        }
        private Color RunColor(InlineSpan span)
        {
            if (span.Url != null && UseLinkColors)
            {
                bool isHovered = hovered == span.Url;
                Color tint = NativeInlineAssets.LinkColor(source, span.Url, isHovered);
                if (historical && span.Icon == null && !isHovered) { tint.r *= .48f; tint.g *= .48f; tint.b *= .48f; }
                return tint;
            }
            Color authored;
            return span.Color != null && ColorUtility.TryParseHtmlString(span.Color, out authored) ? authored : text.color;
        }
        private Rect PlaceIcon(Image image, Vector2 center, Color color)
        {
            // The glyph has already been moved by hanging indentation.
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = text.rectTransform.pivot;
            rect.pivot = new Vector2(.5f, .5f);
            Vector2 size = image.sprite.rect.size;
            size *= text.fontSize / Mathf.Max(size.x, size.y);
            rect.sizeDelta = size;
            rect.localPosition = new Vector3(center.x, center.y, 0);
            rect.localScale = Vector3.one;
            image.color = color;
            refreshIcons = true;
            return new Rect(center - size * .5f, size);
        }
        private void Update()
        {
            foreach (CanvasGroup group in GetComponentsInParent<CanvasGroup>())
                if (!group.interactable)
                {
                    InlineTooltip.Hide(this);
                    if (hovered != null) { hovered = null; if (text != null) text.SetVerticesDirty(); }
                    return;
                }
            if (!Tooltips || text == null || hits.Count == 0) return;
            Vector2 point = Vector2.zero; Vector3 screenPoint; string current = null;
            bool visible = DialoguePointer.TryPosition(out screenPoint) && RectTransformUtility.ScreenPointToLocalPointInRectangle(text.rectTransform, screenPoint, null, out point);
            Rect textBounds = text.rectTransform.rect;
            visible = visible && point.x >= textBounds.xMin - HangingIndent.AlignedAmount(text) && point.x <= textBounds.xMax && point.y >= textBounds.yMin && point.y <= textBounds.yMax;
            if (visible)
                foreach (Mask mask in GetComponentsInParent<Mask>()) if (mask.enabled && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)mask.transform, screenPoint, null)) { visible = false; break; }
            if (visible)
                foreach (RectMask2D mask in GetComponentsInParent<RectMask2D>()) if (mask.enabled && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)mask.transform, screenPoint, null)) { visible = false; break; }
            if (visible) foreach (Hit hit in hits) if (hit.Bounds.Contains(point)) { current = hit.Url; break; }
            if (current != hovered)
            {
                hovered = current; hoverStart = Time.unscaledTime; InlineTooltip.Hide(this); text.SetVerticesDirty();
                if (current != null) Debug.Log("[DeadfireDialog] Inline hover entered " + current);
            }
            if (hovered != null && Time.unscaledTime - hoverStart >= .35f) InlineTooltip.Show(this, hovered);
        }
        private void LateUpdate()
        {
            if (!refreshIcons) return;
            refreshIcons = false;
            // Child graphic updates requested inside a parent mesh rebuild can
            // be discarded by legacy uGUI. Submit them outside that rebuild.
            foreach (Image image in icons.Values) if (image != null) image.SetVerticesDirty();
        }
        protected override void OnDisable() { InlineTooltip.Hide(this); base.OnDisable(); }
    }
}
