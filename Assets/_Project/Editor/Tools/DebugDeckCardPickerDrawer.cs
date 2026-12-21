using Mandato.Infrastructure;
using UnityEditor;
using UnityEngine;

namespace Mandato.Editor
{
    [CustomPropertyDrawer(typeof(AvailableDeckCardPickerAttribute))]
    public sealed class DebugDeckCardPickerDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            int lastDot = property.propertyPath.LastIndexOf('.');
            string parentPath = lastDot >= 0 ? property.propertyPath.Substring(0, lastDot + 1) : string.Empty;

            SerializedProperty poolCardsProp = property.serializedObject.FindProperty(parentPath + "selectablePoolCards");
            SerializedProperty poolLabelsProp = property.serializedObject.FindProperty(parentPath + "selectablePoolLabels");

            if (!Application.isPlaying || poolCardsProp == null || poolCardsProp.arraySize == 0)
            {
                EditorGUI.BeginProperty(position, label, property);
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUI.Popup(position, label.text, 0, new[] { "— Disponível em Play Mode (baralho ativo) —" });
                }
                EditorGUI.EndProperty();
                return;
            }

            int count = poolCardsProp.arraySize;
            var options = new string[count + 1];
            options[0] = "— Selecionar proposta disponível —";

            Object currentObj = property.objectReferenceValue;
            int selectedIndex = 0;

            for (int i = 0; i < count; i++)
            {
                Object cardObj = poolCardsProp.GetArrayElementAtIndex(i).objectReferenceValue;
                string display = (poolLabelsProp != null && i < poolLabelsProp.arraySize)
                    ? poolLabelsProp.GetArrayElementAtIndex(i).stringValue
                    : (cardObj != null ? cardObj.name : "(Nulo)");

                options[i + 1] = string.IsNullOrEmpty(display) ? "(Sem título)" : display;

                if (currentObj != null && ReferenceEquals(currentObj, cardObj))
                {
                    selectedIndex = i + 1;
                }
            }

            EditorGUI.BeginProperty(position, label, property);
            int newIndex = EditorGUI.Popup(position, label.text, selectedIndex, options);
            if (newIndex != selectedIndex)
            {
                property.objectReferenceValue = newIndex > 0
                    ? poolCardsProp.GetArrayElementAtIndex(newIndex - 1).objectReferenceValue
                    : null;
            }
            EditorGUI.EndProperty();
        }
    }
}
