using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    /// <summary>
    /// Gráfico de linha em estilo terminal CRT retrô para exibir o histórico de um atributo na run.
    /// Destaca os pontos INICIAL, ATUAL, MAXIMO e MINIMO usando marcadores agrupados.
    /// </summary>
    public class StatHistoryChart : VisualElement
    {
        private const string MarkerCurrentClass = "marker-current";
        private const string MarkerStartClass = "marker-start";
        private const string MarkerMaxClass = "marker-max";
        private const string MarkerMinClass = "marker-min";

        private static readonly Color GridColor = new Color(0x0b / 255f, 0x29 / 255f, 0x16 / 255f, 1f);
        private static readonly Color AxisColor = new Color(0x16 / 255f, 0x65 / 255f, 0x34 / 255f, 1f);
        private static readonly Color BaselineColor = new Color(0x14 / 255f, 0x53 / 255f, 0x2d / 255f, 1f);
        private static readonly Color LineColor = new Color(0x4a / 255f, 0xde / 255f, 0x80 / 255f, 1f);
        private static readonly Color DotColor = new Color(0x22 / 255f, 0xc5 / 255f, 0x5e / 255f, 1f);

        private struct MarkerGroup
        {
            public int PointIndex;
            public string Tag;
            public string ModifierClass;
            public bool IsCurrent;
            public bool IsMinOnly;
        }

        private readonly List<int> _values = new List<int>();
        private readonly List<MarkerGroup> _groups = new List<MarkerGroup>(4);
        private readonly VisualElement[] _markers = new VisualElement[4];
        private readonly Label[] _markerTags = new Label[4];

        private float _scaleMax = 100f;
        private int _visibleCount;
        private VisualElement _currentMarker;

        public int PointCount => _values.Count;

        public int VisibleCount
        {
            get => _visibleCount;
            set
            {
                int clamped = Mathf.Clamp(value, 0, _values.Count);
                _visibleCount = clamped;
                MarkDirtyRepaint();
                UpdateMarkers();
            }
        }

        public VisualElement CurrentMarker => _currentMarker;

        public StatHistoryChart()
        {
            AddToClassList("stat-chart");
            pickingMode = PickingMode.Ignore;

            generateVisualContent += OnGenerate;
            RegisterCallback<GeometryChangedEvent>(_ => UpdateMarkers());

            for (int i = 0; i < _markers.Length; i++)
            {
                var marker = new VisualElement
                {
                    pickingMode = PickingMode.Ignore
                };
                marker.AddToClassList("stat-chart-marker");
                marker.style.display = DisplayStyle.None;

                var tag = new Label
                {
                    pickingMode = PickingMode.Ignore
                };
                tag.AddToClassList("stat-chart-marker-tag");
                marker.Add(tag);

                Add(marker);
                _markers[i] = marker;
                _markerTags[i] = tag;
            }
        }

        public void SetData(IReadOnlyList<int> values, float scaleMax)
        {
            _values.Clear();
            if (values != null)
            {
                for (int i = 0; i < values.Count; i++)
                {
                    _values.Add(values[i]);
                }
            }

            _scaleMax = scaleMax > 1f ? scaleMax : 100f;
            _visibleCount = Mathf.Clamp(_visibleCount, 0, _values.Count);
            RebuildMarkerGroups();
            MarkDirtyRepaint();
            UpdateMarkers();
        }

        private void RebuildMarkerGroups()
        {
            _groups.Clear();
            _currentMarker = null;

            int n = _values.Count;
            if (n == 0) return;

            if (n == 1)
            {
                _groups.Add(new MarkerGroup
                {
                    PointIndex = 0,
                    Tag = $"{_values[0]}%",
                    ModifierClass = MarkerCurrentClass,
                    IsCurrent = true,
                    IsMinOnly = false
                });
                return;
            }

            int idxStart = 0;
            int idxCur = n - 1;
            int idxMax = 0;
            int idxMin = 0;
            int maxVal = _values[0];
            int minVal = _values[0];

            for (int i = 1; i < n; i++)
            {
                int v = _values[i];
                if (v > maxVal)
                {
                    maxVal = v;
                    idxMax = i;
                }
                if (v < minVal)
                {
                    minVal = v;
                    idxMin = i;
                }
            }

            // Sem prefixos INI/ATUAL e sem combinacoes /MAX ou /MIN.
            AddSingleMarker(idxCur, $"{_values[idxCur]}%", MarkerCurrentClass, isCurrent: true, isMin: false);
            AddSingleMarker(idxStart, $"{_values[idxStart]}%", MarkerStartClass, isCurrent: false, isMin: false);
            AddSingleMarker(idxMax, $"MAX {_values[idxMax]}%", MarkerMaxClass, isCurrent: false, isMin: false);
            AddSingleMarker(idxMin, $"MIN {_values[idxMin]}%", MarkerMinClass, isCurrent: false, isMin: true);
        }

        private void AddSingleMarker(int pointIndex, string label, string modifierClass, bool isCurrent, bool isMin)
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                if (_groups[i].PointIndex == pointIndex)
                    return;
            }

            _groups.Add(new MarkerGroup
            {
                PointIndex = pointIndex,
                Tag = label,
                ModifierClass = modifierClass,
                IsCurrent = isCurrent,
                IsMinOnly = isMin
            });
        }

        private Vector2 GetPointPosition(Rect r, int index)
        {
            int n = _values.Count;
            float x = n <= 1
                ? r.center.x
                : r.xMin + r.width * index / (n - 1);
            float y = r.yMax - Mathf.Clamp01(_values[index] / _scaleMax) * r.height;
            return new Vector2(x, y);
        }

        private void OnGenerate(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (r.width <= 1f || r.height <= 1f) return;

            var p = ctx.painter2D;

            // 1. Grade horizontal em 25%, 50%, 75%, 100%
            p.strokeColor = GridColor;
            p.lineWidth = 1f;
            p.lineCap = LineCap.Butt;
            p.lineJoin = LineJoin.Miter;
            for (int step = 1; step <= 4; step++)
            {
                float gy = r.yMax - r.height * (step * 0.25f);
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin, gy));
                p.LineTo(new Vector2(r.xMax, gy));
                p.Stroke();
            }

            // 2. Eixos esquerdo e inferior
            p.strokeColor = AxisColor;
            p.lineWidth = 2f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.Stroke();

            int n = _values.Count;
            if (n == 0) return;

            // 3. Linha tracejada de referência no valor inicial (traço 6px, intervalo 4px)
            float baseY = r.yMax - Mathf.Clamp01(_values[0] / _scaleMax) * r.height;
            p.strokeColor = BaselineColor;
            p.lineWidth = 1f;
            for (float x = r.xMin; x < r.xMax; x += 10f)
            {
                float xEnd = Mathf.Min(x + 6f, r.xMax);
                p.BeginPath();
                p.MoveTo(new Vector2(x, baseY));
                p.LineTo(new Vector2(xEnd, baseY));
                p.Stroke();
            }

            // 4. Linha do histórico
            int count = Mathf.Clamp(_visibleCount, 0, n);
            if (count >= 2)
            {
                p.strokeColor = LineColor;
                p.lineWidth = 2f;
                p.lineJoin = LineJoin.Miter;
                p.lineCap = LineCap.Butt;
                p.BeginPath();
                Vector2 first = GetPointPosition(r, 0);
                p.MoveTo(first);
                for (int i = 1; i < count; i++)
                {
                    p.LineTo(GetPointPosition(r, i));
                }
                p.Stroke();
            }

            // 5. Pontos quadrados 3x3 quando n <= 48
            if (n <= 48 && count > 0)
            {
                p.fillColor = DotColor;
                for (int i = 0; i < count; i++)
                {
                    Vector2 pt = GetPointPosition(r, i);
                    p.BeginPath();
                    p.MoveTo(new Vector2(pt.x - 1.5f, pt.y - 1.5f));
                    p.LineTo(new Vector2(pt.x + 1.5f, pt.y - 1.5f));
                    p.LineTo(new Vector2(pt.x + 1.5f, pt.y + 1.5f));
                    p.LineTo(new Vector2(pt.x - 1.5f, pt.y + 1.5f));
                    p.ClosePath();
                    p.Fill();
                }
            }
        }

        private void UpdateMarkers()
        {
            Rect r = contentRect;
            bool hasRect = r.width > 1f && r.height > 1f;
            _currentMarker = null;

            for (int i = 0; i < _markers.Length; i++)
            {
                var marker = _markers[i];
                var tag = _markerTags[i];

                if (i >= _groups.Count || !hasRect)
                {
                    marker.style.display = DisplayStyle.None;
                    continue;
                }

                var group = _groups[i];
                if (group.PointIndex >= _visibleCount || group.PointIndex >= _values.Count)
                {
                    marker.style.display = DisplayStyle.None;
                    continue;
                }

                marker.RemoveFromClassList(MarkerCurrentClass);
                marker.RemoveFromClassList(MarkerStartClass);
                marker.RemoveFromClassList(MarkerMaxClass);
                marker.RemoveFromClassList(MarkerMinClass);
                marker.AddToClassList(group.ModifierClass);

                if (group.IsCurrent)
                {
                    _currentMarker = marker;
                }

                tag.text = group.Tag;
                marker.style.display = DisplayStyle.Flex;

                float w = marker.resolvedStyle.width;
                float h = marker.resolvedStyle.height;
                if (float.IsNaN(w) || w <= 0f) w = 10f;
                if (float.IsNaN(h) || h <= 0f) h = 10f;

                Vector2 pt = GetPointPosition(r, group.PointIndex);
                marker.style.left = pt.x - w * 0.5f;
                marker.style.top = pt.y - h * 0.5f;

                bool placeBelow = group.IsMinOnly;
                if (!placeBelow && pt.y - r.yMin < 18f)
                    placeBelow = true;
                else if (placeBelow && r.yMax - pt.y < 18f)
                    placeBelow = false;

                if (placeBelow)
                {
                    tag.style.top = Length.Percent(100f);
                    tag.style.bottom = StyleKeyword.Auto;
                    tag.style.marginTop = 2f;
                    tag.style.marginBottom = 0f;
                }
                else
                {
                    tag.style.bottom = Length.Percent(100f);
                    tag.style.top = StyleKeyword.Auto;
                    tag.style.marginBottom = 2f;
                    tag.style.marginTop = 0f;
                }

                if (pt.x > r.xMax - 75f)
                {
                    tag.style.right = 0f;
                    tag.style.left = StyleKeyword.Auto;
                }
                else
                {
                    tag.style.left = 0f;
                    tag.style.right = StyleKeyword.Auto;
                }
            }
        }
    }
}
