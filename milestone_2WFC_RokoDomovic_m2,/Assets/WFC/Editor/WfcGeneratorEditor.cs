using ProceduralGen.Wfc.Core;
using UnityEditor;
using UnityEngine;

namespace ProceduralGen.Wfc.Editor
{
    [CustomEditor(typeof(WfcGenerator))]
    public sealed class WfcGeneratorEditor : UnityEditor.Editor
    {
        private const float PreviewSize = 160f;

        private SerializedProperty _input;
        private SerializedProperty _settings;
        private SerializedProperty _palette;
        private SerializedProperty _connectivity;

        private static bool _showPalette = true;

        // The input's colours, cached so the texture is not re-read on every repaint
        private Texture2D _cachedTexture;
        private int[] _cachedPalette;

        private WfcGenerator Generator => (WfcGenerator)target;

        private void OnEnable()
        {
            _input = serializedObject.FindProperty("inputImage");
            _settings = serializedObject.FindProperty("settings");
            _palette = serializedObject.FindProperty("palette");
            _connectivity = serializedObject.FindProperty("connectivity");
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable() => EditorApplication.update -= OnEditorUpdate;

        // Update() does not run in edit mode, so the inspector drives animation there
        private void OnEditorUpdate()
        {
            if (Generator == null || !Generator.IsAnimating) return;
            if (!Application.isPlaying) Generator.Tick();
            SceneView.RepaintAll();
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawInput();
            EditorGUILayout.Space();
            DrawSettings();
            EditorGUILayout.Space();
            DrawPalette();
            EditorGUILayout.Space();
            DrawPropertiesExcluding(serializedObject, "m_Script", "inputImage", "settings", "palette");
            DrawConnectivityWarning();

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            DrawControls();
            DrawStatus();
        }

        // ------------------------------------------------------------------ input

        private void DrawInput()
        {
            EditorGUILayout.PropertyField(_input);
            var texture = _input.objectReferenceValue as Texture2D;
            if (texture == null) return;

            if (WfcTextureImport.NeedsFix(texture))
            {
                EditorGUILayout.HelpBox(
                    "WFC needs exact pixel colours: Read/Write on, Point filter, no compression, no resizing, no mipmaps.",
                    MessageType.Warning);
                if (GUILayout.Button("Fix Import Settings"))
                {
                    WfcTextureImport.Fix(texture);
                    _cachedTexture = null;
                }
            }
            else
            {
                EditorGUILayout.LabelField($"Input: {texture.width}×{texture.height} px", EditorStyles.miniLabel);
            }
        }

        // ------------------------------------------------------------------ settings

        private void DrawSettings()
        {
            SerializedProperty property = _settings.Copy();
            SerializedProperty end = property.GetEndProperty();
            int kernel = _settings.FindPropertyRelative("kernelSize").intValue;

            bool enterChildren = true;
            while (property.NextVisible(enterChildren) && !SerializedProperty.EqualContents(property, end))
            {
                enterChildren = false;
                if (property.name == "overlap") DrawOverlap(property, kernel);
                else EditorGUILayout.PropertyField(property, true);
            }
        }

        private static void DrawOverlap(SerializedProperty overlap, int kernel)
        {
            int max = Mathf.Max(1, kernel - 1);
            overlap.intValue = Mathf.Clamp(overlap.intValue, 1, max);

            using (new EditorGUI.DisabledScope(max == 1))
                EditorGUILayout.IntSlider(overlap, 1, max, new GUIContent("Overlap", overlap.tooltip));

            int stride = kernel - overlap.intValue;
            string unit = stride == 1 ? "column/row" : "columns/rows";
            EditorGUILayout.LabelField(" ",
                $"Neighbours share {overlap.intValue} of {kernel}; each new cell adds {stride} {unit}.",
                EditorStyles.miniLabel);
        }

        // ------------------------------------------------------------------ palette

        private void DrawPalette()
        {
            _showPalette = EditorGUILayout.Foldout(_showPalette,
                new GUIContent($"Palette ({_palette.arraySize} colours)", _palette.tooltip), true, EditorStyles.foldoutHeader);
            if (!_showPalette) return;

            int[] inputPalette = InputPalette();
            if (inputPalette != null && !PaletteRules.Matches(inputPalette, Generator.Palette))
            {
                // An empty list is filled in automatically; a different one is only replaced on request
                if (_palette.arraySize == 0) SyncPalette();
                else
                {
                    EditorGUILayout.HelpBox($"The list does not match the input's {inputPalette.Length} colours.", MessageType.Info);
                    if (GUILayout.Button("Sync With Input")) SyncPalette();
                }
            }

            if (_palette.arraySize == 0)
            {
                EditorGUILayout.HelpBox("Assign a readable input image to list its colours.", MessageType.None);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Colour", EditorStyles.miniBoldLabel, GUILayout.Width(70));
                EditorGUILayout.LabelField("Weight ×", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField("Walkable", EditorStyles.miniBoldLabel, GUILayout.Width(60));
            }

            for (int i = 0; i < _palette.arraySize; i++)
            {
                SerializedProperty rule = _palette.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.PropertyField(rule.FindPropertyRelative("colour"), GUIContent.none, GUILayout.Width(70));
                    EditorGUILayout.PropertyField(rule.FindPropertyRelative("weight"), GUIContent.none);
                    GUILayout.Space(20);
                    EditorGUILayout.PropertyField(rule.FindPropertyRelative("walkable"), GUIContent.none, GUILayout.Width(40));
                }
            }
        }

        private int[] InputPalette()
        {
            var texture = _input.objectReferenceValue as Texture2D;
            if (texture != _cachedTexture)
            {
                _cachedTexture = texture;
                _cachedPalette = texture != null && texture.isReadable ? TextureConversion.ToImageData(texture).Palette : null;
            }
            return _cachedPalette;
        }

        private void SyncPalette()
        {
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObject(target, "Sync WFC Palette");
            if (Generator.SyncPaletteWithInput()) EditorUtility.SetDirty(target);
            serializedObject.Update();
        }

        private void DrawConnectivityWarning()
        {
            var mode = (ConnectivityMode)_connectivity.FindPropertyRelative("mode").enumValueIndex;
            if (mode == ConnectivityMode.None) return;

            bool anyWalkable = false;
            for (int i = 0; i < _palette.arraySize; i++)
                anyWalkable |= _palette.GetArrayElementAtIndex(i).FindPropertyRelative("walkable").boolValue;
            if (!anyWalkable)
                EditorGUILayout.HelpBox("Connectivity is on, but no colour is ticked as walkable in the Palette section.",
                                        MessageType.Warning);
        }

        // ------------------------------------------------------------------ controls

        private void DrawControls()
        {
            WfcGenerator generator = Generator;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate")) generator.Generate();
                if (GUILayout.Button("Animate")) generator.BeginAnimated();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Step")) generator.StepOnce();
                using (new EditorGUI.DisabledScope(!generator.IsAnimating))
                    if (GUILayout.Button("Stop")) generator.Stop();
            }
            using (new EditorGUI.DisabledScope(generator.Result == null))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Regenerate Region", "Rebuild the yellow area, keep the rest.")))
                    generator.RegenerateRegion(false);
                if (GUILayout.Button("Animate Region")) generator.RegenerateRegion(true);
            }

            // The generator may write back a randomized seed
            serializedObject.Update();
            SceneView.RepaintAll();
        }

        private void DrawStatus()
        {
            WfcGenerator generator = Generator;
            EditorGUILayout.HelpBox(generator.StatusMessage, MessageType.None);

            Texture2D output = generator.OutputTexture;
            if (output == null) return;

            float aspect = (float)output.height / output.width;
            float width = Mathf.Min(PreviewSize, EditorGUIUtility.currentViewWidth - 40f);
            Rect rect = GUILayoutUtility.GetRect(width, width * aspect, GUILayout.ExpandWidth(false));
            EditorGUI.DrawTextureTransparent(rect, output, ScaleMode.ScaleToFit);
        }
    }
}
