using System;
using Abb2kTools.Utils;
using UnityEditor;
using UnityEngine;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector.Editor;
#endif

namespace Abb2kTools.Editor
{
    [CustomPropertyDrawer(typeof(LockedInputContext<>), true)]
    public class LockedInputContextDrawer : LockedContextDrawer
    {
    }

    [CustomPropertyDrawer(typeof(LockedActionContext<,>), true)]
    public class LockedActionContextDrawer : LockedContextDrawer
    {
    }

    public abstract class LockedContextDrawer : PropertyDrawer
    {
        private const string ContextSuffix = "Context";

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            object context = fieldInfo?.GetValue(property.serializedObject.targetObject);
            EditorGUI.LabelField(position, GetDisplayLabel(label), new GUIContent(GetValueText(context)));
        }

        internal static GUIContent GetDisplayLabel(GUIContent label)
        {
            string displayName = label?.text ?? string.Empty;
            if (displayName.EndsWith(ContextSuffix, StringComparison.OrdinalIgnoreCase))
                displayName = displayName.Substring(0, displayName.Length - ContextSuffix.Length).TrimEnd();

            return new GUIContent(displayName, label?.tooltip);
        }

        internal static string GetValueText(object context)
        {
            object value = context?.GetType().GetProperty(nameof(ActionContext<int, int, int>.Value))?.GetValue(context);
            return value?.ToString() ?? "None";
        }
    }

#if ODIN_INSPECTOR
    [DrawerPriority(DrawerPriorityLevel.ValuePriority)]
    public class LockedContextOdinDrawer : OdinDrawer
    {
        public override bool CanDrawProperty(InspectorProperty property)
        {
            Type type = property.ValueEntry?.TypeOfValue;
            while (type != null)
            {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ActionContext<,,>))
                    return true;

                type = type.BaseType;
            }

            return false;
        }

        protected override void DrawPropertyLayout(GUIContent label)
        {
            object context = Property.ValueEntry.WeakSmartValue;
            GUIContent displayLabel = LockedContextDrawer.GetDisplayLabel(label ?? new GUIContent(Property.NiceName));
            EditorGUILayout.LabelField(displayLabel, new GUIContent(LockedContextDrawer.GetValueText(context)));
        }
    }
#endif
}
