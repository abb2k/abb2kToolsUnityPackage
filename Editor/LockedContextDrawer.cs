using System;
using Abb2kTools.Utils;
using UnityEditor;
using UnityEngine;

namespace Abb2kTools.Editor
{
    [CustomPropertyDrawer(typeof(ActionContext<,,>), true)]
    public class LockedContextDrawer : PropertyDrawer
    {
        private const string ContextSuffix = "Context";

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            string displayName = label.text;
            if (displayName.EndsWith(ContextSuffix, StringComparison.OrdinalIgnoreCase))
                displayName = displayName.Substring(0, displayName.Length - ContextSuffix.Length).TrimEnd();

            object context = fieldInfo?.GetValue(property.serializedObject.targetObject);
            object value = context?.GetType().GetProperty(nameof(ActionContext<int, int, int>.Value))?.GetValue(context);
            string valueText = value?.ToString() ?? "None";

            EditorGUI.LabelField(position, new GUIContent(displayName, label.tooltip), new GUIContent(valueText));
        }
    }
}
