#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine.UIElements;

namespace Abb2kTools.AudioSystem.Editor
{
    [CustomPropertyDrawer(typeof(SoundBase), true)]
    public class SoundBaseDrawer : PropertyDrawer
    {
        private const string MixerGroupPreference = "mixerGroupPreference";
        private const string Sound = "sound";
        private const string ParameterBindings = "parameterBindings";
        private const string SFXIcon = "AudioClip Icon";
        private const string SoundIcon = "AudioSource Icon";
        private const string SFXTypeName = "SoundEffect";
        private const string Prio = "prio";
        private const string SpecificMixerGroup = "specificMixerGroup";
        private const string Volume = "volume";
        private const string Pitch = "pitch";
        private const string Min = "min";
        private const string Max = "max";
        private const string StartSound = "startSound";
        private const string EndSound = "endSound";
        private const string EnterTransitionDuration = "enterTransitionDuration";
        private const string ExitTransitionDuration = "exitTransitionDuration";
        private const string ModulateLoopVolume = "modulateLoopVolume";
        private const string MinLoopVolumeMultiplier = "minLoopVolumeMultiplier";
        private const string StartLoopVolumeMultiplier = "startLoopVolumeMultiplier";
        private const string MaxLoopVolumeMultiplier = "maxLoopVolumeMultiplier";
        private const string LoopVolumeModulationMode = "loopVolumeModulationMode";
        private const string LoopVolumeGrowthRate = "loopVolumeGrowthRate";
        private const string LoopVolumeSineCycleDuration = "loopVolumeSineCycleDuration";
        private const string ModulateLoopPitch = "modulateLoopPitch";
        private const string MinLoopPitchMultiplier = "minLoopPitchMultiplier";
        private const string StartLoopPitchMultiplier = "startLoopPitchMultiplier";
        private const string MaxLoopPitchMultiplier = "maxLoopPitchMultiplier";
        private const string LoopPitchModulationMode = "loopPitchModulationMode";
        private const string LoopPitchGrowthRate = "loopPitchGrowthRate";
        private const string LoopPitchSineCycleDuration = "loopPitchSineCycleDuration";
        private const float FoldoutArrowWidth = 18f;
        private const float SoundTypeIconSize = 16f;
        private const float HeaderIconGap = 2f;
        private const float LoopModulationGraphHeight = 58f;
        private const float WaveformHeaderHeight = 20f;
        private const float WaveformTrackHeight = 88f;
        private const float ExpandedInspectorBoxPadding = 6f;
        
        private static readonly Dictionary<UnityObjectKey, float> _loopingPreviewDurations = new();
        private static readonly Dictionary<UnityObjectKey, bool> _loopModulationFoldouts = new();
        private static readonly Dictionary<UnityObjectKey, bool> _waveformFoldouts = new();
        private static UnityObjectKey _draggingWaveformKey;
        private static readonly AnimationCurve _loopTransitionFadeInCurve =
            AnimationCurve.Linear(0f, 0f, 1f, 1f);
        private static readonly AnimationCurve _loopTransitionFadeOutCurve =
            AnimationCurve.Linear(0f, 1f, 1f, 0f);

        private sealed class LoopingInspectorProperties
        {
            public SerializedProperty LoopSound;
            public SerializedProperty StartSound;
            public SerializedProperty EndSound;
            public SerializedProperty ParameterBindings;
            public readonly List<SerializedProperty> Transitions = new();
            public readonly List<SerializedProperty> Settings = new();
            public readonly List<SerializedProperty> ThreeDSettings = new();
        }

        private sealed class InheritedBindingProperty
        {
            public SerializedObject SerializedObject;
            public SerializedProperty Property;
            public string SourceName;
            public SoundParameterBinding Binding;
        }

        private readonly HashSet<string> _3dProperties = new() 
        { 
            "dopplerLevel", "spread", "rolloff", "minDist", "maxDist" 
        };

        private readonly HashSet<string> _persistentAndRandomizationProperties = new()
        {
            "soundID", "loop"
        };

        private static readonly Dictionary<string, bool> _3dSettingsStates = new();

        static SoundBaseDrawer()
        {
            EditorApplication.contextualPropertyMenu += AddRandomizationMenuItems;
            EditorApplication.update += () =>
            {
                if (EditorAudioPreviewer.IsPlaying)
                {
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                }
            };
        }

        private bool GetFoldoutState(SerializedProperty property, Dictionary<string, bool> dict)
        {
            if (!dict.TryGetValue(property.propertyPath, out bool isExpanded))
            {
                isExpanded = false;
                dict[property.propertyPath] = isExpanded;
            }
            return isExpanded;
        }

        private void SetFoldoutState(SerializedProperty property, Dictionary<string, bool> dict, bool value)
        {
            dict[property.propertyPath] = value;
        }

        private static bool GetLoopModulationFoldoutState(SerializedProperty property, string foldoutKey)
        {
            UnityObjectKey key = new(
                UnityObjectIdentity.GetKey(property.serializedObject.targetObject),
                property.propertyPath,
                foldoutKey);
            if (!_loopModulationFoldouts.TryGetValue(key, out bool isExpanded))
            {
                isExpanded = false;
                _loopModulationFoldouts[key] = isExpanded;
            }

            return isExpanded;
        }

        private static void SetLoopModulationFoldoutState(
            SerializedProperty property,
            string foldoutKey,
            bool isExpanded)
        {
            UnityObjectKey key = new(
                UnityObjectIdentity.GetKey(property.serializedObject.targetObject),
                property.propertyPath,
                foldoutKey);
            _loopModulationFoldouts[key] = isExpanded;
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float expandedBoxPadding = property.isExpanded ? ExpandedInspectorBoxPadding * 2f : 0f;
            if (property.isExpanded && IsLoopingSound(property))
                return GetLoopingInspectorHeight(property) + expandedBoxPadding;

            float height = EditorGUIUtility.singleLineHeight;

            if (property.isExpanded)
            {
                SerializedProperty iterator = property.Copy();
                SerializedProperty endProperty = iterator.GetEndProperty();
                bool enterChildren = true;

                List<SerializedProperty> threeDProps = new();
                List<SerializedProperty> persistentAndRandProps = new();
                List<SerializedProperty> optionsProps = new();

                bool captureOptions = false;

                while (iterator.NextVisible(enterChildren))
                {
                    if (SerializedProperty.EqualContents(iterator, endProperty)) break;

                    enterChildren = false;

                    if (iterator.name == ParameterBindings)
                        continue;

                    if (_3dProperties.Contains(iterator.name))
                    {
                        threeDProps.Add(iterator.Copy());
                        continue;
                    }

                    if (_persistentAndRandomizationProperties.Contains(iterator.name))
                    {
                        persistentAndRandProps.Add(iterator.Copy());
                        continue;
                    }

                    if (iterator.name == MixerGroupPreference)
                        captureOptions = true;

                    if (captureOptions)
                    {
                        optionsProps.Add(iterator.Copy());
                        if (iterator.name == Prio)
                            captureOptions = false;

                        continue;
                    }

                    height += GetSoundBaseFieldHeight(iterator) + EditorGUIUtility.standardVerticalSpacing;

                    if (iterator.name == Sound)
                    {
                        bool hasBoundProperties = HasBoundSoundProperties(property);
                        int previewButtonCount = hasBoundProperties ? 2 : 1;
                        height += (EditorGUIUtility.singleLineHeight * previewButtonCount) +
                                  (EditorGUIUtility.standardVerticalSpacing * previewButtonCount);
                        if (IsLoopingSound(property))
                            height += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
                        float waveformHeight = GetWaveformPreviewHeight(property);
                        if (waveformHeight > 0f)
                            height += waveformHeight + EditorGUIUtility.standardVerticalSpacing;
                    }
                }

                if (persistentAndRandProps.Count > 0)
                {
                    float boxContentHeight = 0f;
                    foreach (var prop in persistentAndRandProps)
                    {
                        boxContentHeight += GetSoundBaseFieldHeight(prop) + EditorGUIUtility.standardVerticalSpacing;
                    }
                    float boxPadding = 8f; 
                    height += boxContentHeight + boxPadding + EditorGUIUtility.standardVerticalSpacing;
                }

                if (optionsProps.Count > 0)
                {
                    float boxContentHeight = 0f;
                    foreach (var prop in optionsProps)
                    {
                        boxContentHeight += GetSoundBaseFieldHeight(prop) + EditorGUIUtility.standardVerticalSpacing;
                    }
                    float boxHeaderHeight = 22f;
                    height += boxHeaderHeight + boxContentHeight + 8f + EditorGUIUtility.standardVerticalSpacing;
                }

                SerializedProperty parameterBindings = property.FindPropertyRelative(ParameterBindings);
                float parameterBindingsHeight = GetParameterBindingsBoxHeight(parameterBindings, property);
                if (parameterBindingsHeight > 0f)
                    height += parameterBindingsHeight + EditorGUIUtility.standardVerticalSpacing;

                float headerHeight = 20f;
                height += headerHeight + EditorGUIUtility.standardVerticalSpacing;

                if (GetFoldoutState(property, _3dSettingsStates))
                {
                    foreach (var prop3D in threeDProps)
                    {
                        height += GetSoundBaseFieldHeight(prop3D) + EditorGUIUtility.standardVerticalSpacing;
                    }
                    height += 5f; 
                }
            }

            return height + EditorGUIUtility.standardVerticalSpacing + expandedBoxPadding;
        }

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            GUIContent label = new(property.displayName);
            float height = GetPropertyHeight(property, label);
            SerializedObject serializedObject = property.serializedObject;
            IMGUIContainer container = null;
            container = new IMGUIContainer(() =>
            {
                serializedObject.Update();
                float currentHeight = GetPropertyHeight(property, label);
                if (!Mathf.Approximately(height, currentHeight))
                {
                    height = currentHeight;
                    container.style.height = height;
                }

                Rect position = GUILayoutUtility.GetRect(0f, height, GUILayout.ExpandWidth(true));
                OnGUI(position, property, label);
                serializedObject.ApplyModifiedProperties();
            });
            container.style.height = height;
            container.style.flexShrink = 0f;
            return container;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            if (property.isExpanded)
            {
                GUI.Box(position, GUIContent.none, EditorStyles.helpBox);
                position.x += ExpandedInspectorBoxPadding;
                position.y += ExpandedInspectorBoxPadding;
                position.width -= ExpandedInspectorBoxPadding * 2f;
                position.height -= ExpandedInspectorBoxPadding * 2f;
            }

            GUIContent displayLabel = new(label);
            string typeName = property.type.Replace("managedReference<", "").Replace(">", "");
            if (property.isExpanded) 
                displayLabel.text = $"{label.text} <{typeName}>";
            else
                displayLabel.text = $"{label.text}";

            if (typeName.Contains(SFXTypeName) || IsLoopingSound(property))
            {
                displayLabel.image = EditorGUIUtility.IconContent(SFXIcon).image;
            }
            else
            {
                displayLabel.image = EditorGUIUtility.IconContent(SoundIcon).image;
            }

            SerializedProperty soundProp = property.FindPropertyRelative(Sound);
            bool isAdvancedAudioSource = property.serializedObject.targetObject is AdvancedAudioSource;

            float labelWidth = EditorStyles.foldout.CalcSize(displayLabel).x + 15f; 
            
            float rightElementsWidth = 0f;
            if (!property.isExpanded && !isAdvancedAudioSource &&
                soundProp != null && soundProp.objectReferenceValue != null)
            {
                rightElementsWidth = 35f;
            }

            float labelSpacingOffset = -45f; 
            float headerContentOffset = (isAdvancedAudioSource ? 0f : FoldoutArrowWidth) +
                                        SoundTypeIconSize + HeaderIconGap;
            if (position.width - rightElementsWidth < headerContentOffset)
                rightElementsWidth = 0f;

            float leftOffset = position.x + Mathf.Max(
                labelWidth + labelSpacingOffset,
                headerContentOffset + HeaderIconGap);
            float rightBound = position.x + position.width - rightElementsWidth - 5f;
            float availableWidth = rightBound - leftOffset;

            Rect foldoutRect = new(
                position.x,
                position.y,
                Mathf.Min(position.width - rightElementsWidth, labelWidth),
                EditorGUIUtility.singleLineHeight
            );

            Rect iconRect = new(
                position.x + headerContentOffset - SoundTypeIconSize - HeaderIconGap,
                position.y + (EditorGUIUtility.singleLineHeight - SoundTypeIconSize) * 0.5f,
                SoundTypeIconSize,
                SoundTypeIconSize);
            float labelTextX = position.x + headerContentOffset;
            if (isAdvancedAudioSource)
            {
                property.isExpanded = true;
                GUI.Label(
                    new Rect(
                        labelTextX,
                        position.y,
                        Mathf.Max(0f, foldoutRect.xMax - labelTextX),
                        foldoutRect.height),
                    displayLabel.text,
                    EditorStyles.boldLabel);
            }
            else
            {
                Rect foldoutArrowRect = new(
                    position.x,
                    position.y,
                    FoldoutArrowWidth,
                    EditorGUIUtility.singleLineHeight);
                property.isExpanded = EditorGUI.Foldout(
                    foldoutArrowRect,
                    property.isExpanded,
                    GUIContent.none,
                    false);

                Event currentEvent = Event.current;
                if (currentEvent.type == EventType.MouseDown &&
                    currentEvent.button == 0 &&
                    foldoutRect.Contains(currentEvent.mousePosition) &&
                    !foldoutArrowRect.Contains(currentEvent.mousePosition))
                {
                    property.isExpanded = !property.isExpanded;
                    GUI.changed = true;
                    currentEvent.Use();
                }

                GUIStyle foldoutTextStyle = EditorStyles.foldout;
                float textStylePadding = foldoutTextStyle.padding.left;
                GUI.Label(
                    new Rect(
                        labelTextX - textStylePadding,
                        position.y,
                        Mathf.Max(0f, foldoutRect.xMax - labelTextX + textStylePadding),
                        foldoutRect.height),
                    displayLabel.text,
                    foldoutTextStyle);
            }

            GUI.DrawTexture(iconRect, displayLabel.image, ScaleMode.ScaleToFit, true);

            if (!property.isExpanded)
            {
                if (soundProp != null && availableWidth > 40f)
                {
                    Rect soundFieldRect = new(
                        leftOffset,
                        position.y,
                        availableWidth,
                        EditorGUIUtility.singleLineHeight
                    );

                    EditorGUI.PropertyField(soundFieldRect, soundProp, GUIContent.none);

                    if (rightElementsWidth > 0f && soundProp.objectReferenceValue != null)
                    {
                        Rect tinyButtonRect = new(
                            position.x + position.width - 30,
                            position.y,
                            30,
                            EditorGUIUtility.singleLineHeight
                        );

                        GUI.backgroundColor = new Color(0.7f, 1f, 0.7f);
                        
                        bool isShiftClick = Event.current.shift;
                        GUIContent tinyBtnContent = new GUIContent("▶", "Click to preview\nShift-Click to preview with 3D settings in Scene");
                        
                        if (GUI.Button(tinyButtonRect, tinyBtnContent, EditorStyles.miniButton))
                        {
                            TriggerPreview(property, isShiftClick);
                        }
                        GUI.backgroundColor = Color.white;
                    }
                }
            }

            float currentY = position.y + EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

            if (property.isExpanded && IsLoopingSound(property))
            {
                DrawLoopingInspector(position, property, currentY);
                EditorGUI.EndProperty();
                return;
            }

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;

                SerializedProperty iterator = property.Copy();
                SerializedProperty endProperty = iterator.GetEndProperty();
                bool enterChildren = true;

                SerializedProperty prefProp = property.FindPropertyRelative(MixerGroupPreference);
                List<SerializedProperty> threeDProps = new();
                List<SerializedProperty> persistentAndRandProps = new();
                List<SerializedProperty> optionsProps = new();

                while (iterator.NextVisible(enterChildren))
                {
                    if (SerializedProperty.EqualContents(iterator, endProperty)) break;

                    enterChildren = false;

                    if (iterator.name == ParameterBindings)
                        continue;

                    if (_3dProperties.Contains(iterator.name))
                    {
                        threeDProps.Add(iterator.Copy());
                        continue; 
                    }

                    if (_persistentAndRandomizationProperties.Contains(iterator.name))
                    {
                        persistentAndRandProps.Add(iterator.Copy());
                        continue;
                    }

                    if (iterator.name == MixerGroupPreference)
                    {
                        optionsProps.Add(iterator.Copy());
                        
                        while (iterator.NextVisible(false))
                        {
                            if (SerializedProperty.EqualContents(iterator, endProperty)) break;

                            if (_3dProperties.Contains(iterator.name) || _persistentAndRandomizationProperties.Contains(iterator.name))
                            {
                                continue;
                            }
                            optionsProps.Add(iterator.Copy());

                            if (iterator.name == Prio) break;
                        }

                        continue;
                    }

                    float propHeight = GetSoundBaseFieldHeight(iterator);
                    Rect rect = new(position.x, currentY, position.width, propHeight);
                    if (iterator.name == Sound && IsLoopingSound(property))
                        EditorGUI.PropertyField(rect, iterator, new GUIContent("Looping Sound"), true);
                    else
                        DrawSoundBaseField(rect, property, iterator);
                    currentY += propHeight + EditorGUIUtility.standardVerticalSpacing;

                    if (iterator.name == Sound)
                    {
                        if (IsLoopingSound(property))
                        {
                            Rect durationRect = new(position.x, currentY, position.width, EditorGUIUtility.singleLineHeight);
                            EditorGUI.BeginChangeCheck();
                            float duration = EditorGUI.FloatField(durationRect, "Preview Duration (seconds)", GetLoopingPreviewDuration(property));
                            if (EditorGUI.EndChangeCheck())
                                SetLoopingPreviewDuration(property, Mathf.Max(0f, duration));

                            currentY += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
                        }

                        float buttonSpacing = EditorGUIUtility.standardVerticalSpacing;
                        float buttonLineHeight = EditorGUIUtility.singleLineHeight;
                        bool hasBoundProperties = HasBoundSoundProperties(property);
                        int previewButtonCount = hasBoundProperties ? 2 : 1;
                        Rect buttonRectFull = new(
                            position.x,
                            currentY,
                            position.width,
                            buttonLineHeight * previewButtonCount +
                            (hasBoundProperties ? buttonSpacing : 0f));
                        buttonRectFull = EditorGUI.IndentedRect(buttonRectFull);

                        if (soundProp != null && soundProp.objectReferenceValue != null)
                        {
                            float playButtonWidth = buttonRectFull.width - 80f;
                            Rect playBtnRect = new Rect(
                                buttonRectFull.x,
                                buttonRectFull.y,
                                playButtonWidth,
                                buttonLineHeight);
                            Rect stopBtnRect = new Rect(buttonRectFull.xMax - 75f, buttonRectFull.y, 75f, buttonRectFull.height);
                            
                            GUI.backgroundColor = new Color(0.7f, 1f, 0.7f);

                            bool isShiftClick = Event.current.shift;
                            GUIContent playBtnContent = new GUIContent("▶ Preview", "Preview as before\nShift-Click to preview with 3D settings in Scene");

                            if (GUI.Button(playBtnRect, playBtnContent))
                            {
                                TriggerPreview(property, isShiftClick);
                            }

                            if (hasBoundProperties)
                            {
                                Rect boundPlayBtnRect = new Rect(
                                    buttonRectFull.x,
                                    buttonRectFull.y + buttonLineHeight + buttonSpacing,
                                    playButtonWidth,
                                    buttonLineHeight);
                                GUIContent boundPlayBtnContent = new GUIContent(
                                    "▶ Bound Preview",
                                    "Preview using the Preview Input values of bound sound properties");
                                if (GUI.Button(boundPlayBtnRect, boundPlayBtnContent))
                                    TriggerPreview(property, isShiftClick, true);
                            }
                                                        
                            GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
                            if (GUI.Button(stopBtnRect, "■ Stop"))
                            {
                                EditorAudioPreviewer.StopPreview();
                            }
                            
                            GUI.backgroundColor = Color.white;
                        }
                        else
                        {
                            EditorGUI.BeginDisabledGroup(true);
                            GUI.Button(buttonRectFull, "Assign a Sound to Preview");
                            EditorGUI.EndDisabledGroup();
                        }

                        currentY += buttonRectFull.height + EditorGUIUtility.standardVerticalSpacing;
                        DrawPreviewWaveform(position, ref currentY, property);
                    }
                }

                if (persistentAndRandProps.Count > 0)
                {
                    float boxContentHeight = 0f;
                    foreach (var prop in persistentAndRandProps)
                    {
                        boxContentHeight += GetSoundBaseFieldHeight(prop) + EditorGUIUtility.standardVerticalSpacing;
                    }
                    float boxHeight = boxContentHeight + 4f;
                    Rect boxRect = new(position.x, currentY, position.width, boxHeight);
                    GUI.Box(boxRect, GUIContent.none, EditorStyles.helpBox);

                    float innerY = boxRect.y + 4f;
                    foreach (var prop in persistentAndRandProps)
                    {
                        float propHeight = GetSoundBaseFieldHeight(prop);
                        Rect propRect = new(boxRect.x + 6, innerY, boxRect.width - 12, propHeight);

                        if (prop.name.Equals("soundID") && prop.propertyType == SerializedPropertyType.String)
                        {
                            float buttonWidth = 60f;
                            float spacing = 5f;
                            float singleLineHeight = EditorGUIUtility.singleLineHeight;

                            Rect buttonRect = new(
                                propRect.x + propRect.width - buttonWidth, 
                                propRect.y + propRect.height - singleLineHeight,
                                buttonWidth, 
                                singleLineHeight
                            );
                            
                            propRect.width -= buttonWidth + spacing;

                            if (GUI.Button(buttonRect, "Random"))
                            {
                                prop.stringValue = "SND_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
                            }
                        }

                        DrawSoundBaseField(propRect, property, prop);

                        innerY += propHeight + EditorGUIUtility.standardVerticalSpacing;
                    }

                    currentY += boxHeight + EditorGUIUtility.standardVerticalSpacing;
                }

                if (optionsProps.Count > 0)
                {
                    float boxContentHeight = 0f;
                    foreach (var prop in optionsProps)
                    {
                        boxContentHeight += GetSoundBaseFieldHeight(prop) + EditorGUIUtility.standardVerticalSpacing;
                    }
                    float boxHeight = 22f + boxContentHeight + 6f;
                    Rect boxRect = new(position.x, currentY, position.width, boxHeight);
                    GUI.Box(boxRect, GUIContent.none, EditorStyles.helpBox);

                    Rect labelRect = new(boxRect.x + 6, boxRect.y + 4, boxRect.width - 12, 18f);
                    EditorGUI.LabelField(labelRect, IsLoopingSound(property) ? "Looping Sound Settings" : "Options", EditorStyles.boldLabel);

                    float innerY = boxRect.y + 22f;
                    foreach (var prop in optionsProps)
                    {
                        float propHeight = GetSoundBaseFieldHeight(prop);
                        Rect propRect = new(boxRect.x + 10, innerY, boxRect.width - 20, propHeight);

                        bool disableField = 
                            prop.name == SpecificMixerGroup &&
                            prefProp != null &&
                            prefProp.enumValueIndex == (int)SoundBase.MixerGroupPreference.Preferred
                        ;

                        if (disableField)
                            EditorGUI.BeginDisabledGroup(true);

                        if (disableField)
                            DrawPreferredMixerGroupField(propRect, property, prop);
                        else
                            DrawSoundBaseField(propRect, property, prop);
                    
                        if (disableField)
                            EditorGUI.EndDisabledGroup();

                        innerY += propHeight + EditorGUIUtility.standardVerticalSpacing;
                    }

                    currentY += boxHeight + EditorGUIUtility.standardVerticalSpacing;
                }

                DrawParameterBindingsBox(
                    position,
                    ref currentY,
                    property.FindPropertyRelative(ParameterBindings),
                    property);

                float contentHeight = 0f;
                bool isExpanded = GetFoldoutState(property, _3dSettingsStates);

                if (isExpanded)
                {
                    foreach (var prop3D in threeDProps)
                    {
                        contentHeight += GetSoundBaseFieldHeight(prop3D) + EditorGUIUtility.standardVerticalSpacing;
                    }
                }

                float headerHeight = 20f;
                float totalBoxHeight = headerHeight + (isExpanded ? contentHeight + 5f : 0f);

                Rect boxRect3D = new(position.x, currentY, position.width, totalBoxHeight);
                GUI.Box(boxRect3D, GUIContent.none, EditorStyles.helpBox);

                Rect foldoutRect2 = new(boxRect3D.x + 5, boxRect3D.y + 2, boxRect3D.width - 10, headerHeight);

                bool newIsExpanded = EditorGUI.Foldout(foldoutRect2, isExpanded, "3D Sound Settings", true, EditorStyles.foldout);
                if (newIsExpanded != isExpanded)
                {
                    SetFoldoutState(property, _3dSettingsStates, newIsExpanded);
                }

                currentY += headerHeight + EditorGUIUtility.standardVerticalSpacing;

                if (newIsExpanded)
                {
                    EditorGUI.indentLevel++;
                    foreach (var prop3D in threeDProps)
                    {
                        float propHeight = GetSoundBaseFieldHeight(prop3D);
                        Rect rect = new(position.x + 15, currentY, position.width - 25, propHeight);
                        DrawSoundBaseField(rect, property, prop3D);
                        currentY += propHeight + EditorGUIUtility.standardVerticalSpacing;
                    }
                    EditorGUI.indentLevel--;
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        private LoopingInspectorProperties CollectLoopingInspectorProperties(SerializedProperty property)
        {
            LoopingInspectorProperties result = new();
            SerializedProperty iterator = property.Copy();
            SerializedProperty endProperty = iterator.GetEndProperty();
            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren))
            {
                if (SerializedProperty.EqualContents(iterator, endProperty)) break;
                enterChildren = false;

                SerializedProperty child = iterator.Copy();
                switch (child.name)
                {
                    case Sound:
                        result.LoopSound = child;
                        break;
                    case StartSound:
                        result.StartSound = child;
                        break;
                    case EndSound:
                        result.EndSound = child;
                        break;
                    case ParameterBindings:
                        result.ParameterBindings = child;
                        break;
                    case EnterTransitionDuration:
                    case ExitTransitionDuration:
                        result.Transitions.Add(child);
                        break;
                    case ModulateLoopVolume:
                    case MinLoopVolumeMultiplier:
                    case StartLoopVolumeMultiplier:
                    case MaxLoopVolumeMultiplier:
                    case LoopVolumeModulationMode:
                    case LoopVolumeGrowthRate:
                    case LoopVolumeSineCycleDuration:
                    case ModulateLoopPitch:
                    case MinLoopPitchMultiplier:
                    case StartLoopPitchMultiplier:
                    case MaxLoopPitchMultiplier:
                    case LoopPitchModulationMode:
                    case LoopPitchGrowthRate:
                    case LoopPitchSineCycleDuration:
                        break;
                    default:
                        if (_3dProperties.Contains(child.name))
                            result.ThreeDSettings.Add(child);
                        else
                            result.Settings.Add(child);
                        break;
                }
            }

            return result;
        }

        private float GetLoopingInspectorHeight(SerializedProperty property)
        {
            LoopingInspectorProperties properties = CollectLoopingInspectorProperties(property);
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float height = EditorGUIUtility.singleLineHeight + spacing;
            height += GetSoundBaseFieldHeight(properties.LoopSound) + spacing;
            height += EditorGUIUtility.singleLineHeight + spacing;
            int previewButtonCount = HasBoundSoundProperties(property) ? 2 : 1;
            height += EditorGUIUtility.singleLineHeight * previewButtonCount +
                      spacing * (previewButtonCount - 1) + spacing;
            float waveformHeight = GetWaveformPreviewHeight(property);
            if (waveformHeight > 0f)
                height += waveformHeight + spacing;
            height += GetLoopingPropertyGroupHeight(properties.Transitions, property) + spacing;
            height += GetLoopModulationGroupHeight(
                property,
                "volume",
                MinLoopVolumeMultiplier,
                StartLoopVolumeMultiplier,
                MaxLoopVolumeMultiplier,
                LoopVolumeModulationMode,
                LoopVolumeGrowthRate,
                LoopVolumeSineCycleDuration) + spacing;
            height += GetLoopModulationGroupHeight(
                property,
                "pitch",
                MinLoopPitchMultiplier,
                StartLoopPitchMultiplier,
                MaxLoopPitchMultiplier,
                LoopPitchModulationMode,
                LoopPitchGrowthRate,
                LoopPitchSineCycleDuration) + spacing;
            height += GetLoopingSettingsGroupHeight(properties, property) + spacing;
            float parameterBindingsHeight = GetParameterBindingsBoxHeight(properties.ParameterBindings, property);
            if (parameterBindingsHeight > 0f)
                height += parameterBindingsHeight + spacing;
            height += GetLoopingThreeDSettingsGroupHeight(properties, property) + spacing;
            height += GetSoundBaseFieldHeight(properties.StartSound) + spacing;
            height += GetSoundBaseFieldHeight(properties.EndSound) + spacing;
            return height + spacing;
        }

        private float GetLoopingPropertyGroupHeight(List<SerializedProperty> properties, SerializedProperty soundBaseProperty)
        {
            float height = 22f + 8f;
            foreach (SerializedProperty prop in properties)
                height += GetSoundBaseFieldHeight(prop) + EditorGUIUtility.standardVerticalSpacing;

            return height;
        }

        private float GetLoopModulationGroupHeight(
            SerializedProperty property,
            string foldoutKey,
            string minField,
            string startField,
            string maxField,
            string modeField,
            string growthRateField,
            string sineCycleDurationField)
        {
            if (!GetLoopModulationFoldoutState(property, foldoutKey))
                return 22f;

            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float height = 22f + 8f + LoopModulationGraphHeight + spacing;
            height += GetSoundBaseFieldHeight(property.FindPropertyRelative(minField)) + spacing;
            height += GetSoundBaseFieldHeight(property.FindPropertyRelative(startField)) + spacing;
            height += GetSoundBaseFieldHeight(property.FindPropertyRelative(maxField)) + spacing;
            SerializedProperty mode = property.FindPropertyRelative(modeField);
            height += GetSoundBaseFieldHeight(mode) + spacing;
            string modeSpecificField = mode.enumValueIndex == (int)SoundLoopModulationMode.SineWave
                ? sineCycleDurationField
                : growthRateField;
            height += GetSoundBaseFieldHeight(property.FindPropertyRelative(modeSpecificField)) + spacing;
            return height;
        }

        private float GetLoopingSettingsGroupHeight(LoopingInspectorProperties properties, SerializedProperty soundBaseProperty)
        {
            float height = 22f + 8f;
            foreach (SerializedProperty prop in properties.Settings)
                height += GetSoundBaseFieldHeight(prop) + EditorGUIUtility.standardVerticalSpacing;

            return height;
        }

        private float GetLoopingThreeDSettingsGroupHeight(LoopingInspectorProperties properties, SerializedProperty soundBaseProperty)
        {
            float height = 20f;
            if (GetFoldoutState(soundBaseProperty, _3dSettingsStates))
            {
                height += 5f;
                foreach (SerializedProperty prop in properties.ThreeDSettings)
                    height += GetSoundBaseFieldHeight(prop) + EditorGUIUtility.standardVerticalSpacing;
            }

            return height;
        }

        private void DrawLoopingInspector(Rect position, SerializedProperty property, float currentY)
        {
            LoopingInspectorProperties properties = CollectLoopingInspectorProperties(property);
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            EditorGUI.indentLevel++;

            if (properties.LoopSound != null)
            {
                float height = GetSoundBaseFieldHeight(properties.LoopSound);
                Rect rect = new(position.x, currentY, position.width, height);
                EditorGUI.PropertyField(rect, properties.LoopSound, new GUIContent("Loop Sound"), true);
                currentY += height + spacing;
            }

            Rect durationRect = new(position.x, currentY, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.BeginChangeCheck();
            float duration = EditorGUI.FloatField(
                durationRect,
                "Preview Duration (seconds)",
                GetLoopingPreviewDuration(property));
            if (EditorGUI.EndChangeCheck())
                SetLoopingPreviewDuration(property, Mathf.Max(0f, duration));
            currentY += EditorGUIUtility.singleLineHeight + spacing;

            int previewButtonCount = HasBoundSoundProperties(property) ? 2 : 1;
            float controlsHeight = EditorGUIUtility.singleLineHeight * previewButtonCount +
                                   spacing * (previewButtonCount - 1);
            Rect controlsRect = EditorGUI.IndentedRect(new Rect(position.x, currentY, position.width, controlsHeight));
            if (properties.LoopSound != null && properties.LoopSound.objectReferenceValue != null)
            {
                Rect playRect = new(controlsRect.x, controlsRect.y, controlsRect.width - 80f, EditorGUIUtility.singleLineHeight);
                Rect stopRect = new(controlsRect.xMax - 75f, controlsRect.y, 75f, controlsRect.height);

                GUI.backgroundColor = new Color(0.7f, 1f, 0.7f);
                if (GUI.Button(playRect, new GUIContent("▶ Preview Audio Settings")))
                    TriggerPreview(property, Event.current.shift);

                if (previewButtonCount > 1)
                {
                    Rect boundPlayRect = new(
                        controlsRect.x,
                        controlsRect.y + EditorGUIUtility.singleLineHeight + spacing,
                        controlsRect.width - 80f,
                        EditorGUIUtility.singleLineHeight);
                    if (GUI.Button(boundPlayRect, new GUIContent(
                            "▶ Bound Preview",
                            "Preview using the Preview Input values of bound sound properties")))
                    {
                        TriggerPreview(property, Event.current.shift, true);
                    }
                }

                GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
                if (GUI.Button(stopRect, "■ Stop"))
                    EditorAudioPreviewer.StopPreview();
                GUI.backgroundColor = Color.white;
            }
            else
            {
                EditorGUI.BeginDisabledGroup(true);
                GUI.Button(controlsRect, "Assign a Sound to Preview");
                EditorGUI.EndDisabledGroup();
            }
            currentY += controlsHeight + spacing;
            DrawPreviewWaveform(position, ref currentY, property);

            float transitionHeight = GetLoopingPropertyGroupHeight(properties.Transitions, property);
            Rect transitionRect = new(position.x, currentY, position.width, transitionHeight);
            GUI.Box(transitionRect, GUIContent.none, EditorStyles.helpBox);
            EditorGUI.LabelField(
                new Rect(transitionRect.x + 6f, transitionRect.y + 4f, transitionRect.width - 12f, 18f),
                "Loop Transitions",
                EditorStyles.boldLabel);
            float transitionY = transitionRect.y + 22f;
            foreach (SerializedProperty prop in properties.Transitions)
            {
                float height = GetSoundBaseFieldHeight(prop);
                Rect rect = new(transitionRect.x + 10f, transitionY, transitionRect.width - 20f, height);
                EditorGUI.PropertyField(rect, prop, true);
                transitionY += height + spacing;
            }
            currentY += transitionHeight + spacing;

            DrawLoopModulationGroup(
                position,
                ref currentY,
                property,
                "Volume Modulation",
                "volume",
                ModulateLoopVolume,
                MinLoopVolumeMultiplier,
                StartLoopVolumeMultiplier,
                MaxLoopVolumeMultiplier,
                LoopVolumeModulationMode,
                LoopVolumeGrowthRate,
                LoopVolumeSineCycleDuration);
            DrawLoopModulationGroup(
                position,
                ref currentY,
                property,
                "Pitch Modulation",
                "pitch",
                ModulateLoopPitch,
                MinLoopPitchMultiplier,
                StartLoopPitchMultiplier,
                MaxLoopPitchMultiplier,
                LoopPitchModulationMode,
                LoopPitchGrowthRate,
                LoopPitchSineCycleDuration);

            float settingsHeight = GetLoopingSettingsGroupHeight(properties, property);
            Rect settingsRect = new(position.x, currentY, position.width, settingsHeight);
            GUI.Box(settingsRect, GUIContent.none, EditorStyles.helpBox);
            EditorGUI.LabelField(
                new Rect(settingsRect.x + 6f, settingsRect.y + 4f, settingsRect.width - 12f, 18f),
                "Looping Sound Settings",
                EditorStyles.boldLabel);
            float settingsY = settingsRect.y + 22f;
            SerializedProperty mixerPreference = property.FindPropertyRelative(MixerGroupPreference);
            foreach (SerializedProperty prop in properties.Settings)
            {
                float height = GetSoundBaseFieldHeight(prop);
                Rect rect = new(settingsRect.x + 10f, settingsY, settingsRect.width - 20f, height);
                bool showPreferredMixer = prop.name == SpecificMixerGroup &&
                    mixerPreference != null &&
                    mixerPreference.enumValueIndex == (int)SoundBase.MixerGroupPreference.Preferred;
                if (showPreferredMixer)
                {
                    EditorGUI.BeginDisabledGroup(true);
                    DrawPreferredMixerGroupField(rect, property, prop);
                    EditorGUI.EndDisabledGroup();
                }
                else
                {
                    DrawSoundBaseField(rect, property, prop);
                }
                settingsY += height + spacing;
            }

            currentY += settingsHeight + spacing;
            DrawParameterBindingsBox(position, ref currentY, properties.ParameterBindings, property);

            float threeDHeight = 20f;
            bool showThreeDSettings = GetFoldoutState(property, _3dSettingsStates);
            if (showThreeDSettings)
            {
                threeDHeight += 5f;
                foreach (SerializedProperty prop in properties.ThreeDSettings)
                    threeDHeight += GetSoundBaseFieldHeight(prop) + spacing;
            }
            Rect threeDRect = new(position.x, currentY, position.width, threeDHeight);
            GUI.Box(threeDRect, GUIContent.none, EditorStyles.helpBox);
            bool newShowThreeDSettings = EditorGUI.Foldout(
                new Rect(threeDRect.x + 5f, threeDRect.y + 2f, threeDRect.width - 10f, 18f),
                showThreeDSettings,
                "3D Sound Settings",
                true,
                EditorStyles.foldout);
            if (newShowThreeDSettings != showThreeDSettings)
                SetFoldoutState(property, _3dSettingsStates, newShowThreeDSettings);

            if (newShowThreeDSettings)
            {
                float threeDY = threeDRect.y + 20f;
                foreach (SerializedProperty prop in properties.ThreeDSettings)
                {
                    float height = GetSoundBaseFieldHeight(prop);
                    Rect rect = new(threeDRect.x + 10f, threeDY, threeDRect.width - 20f, height);
                    DrawSoundBaseField(rect, property, prop);
                    threeDY += height + spacing;
                }
            }
            currentY += threeDHeight + spacing;

            DrawLoopingEffectField(position, ref currentY, properties.StartSound, "Start Sound", spacing);
            DrawLoopingEffectField(position, ref currentY, properties.EndSound, "End Sound", spacing);
            EditorGUI.indentLevel--;
        }

        private void DrawLoopModulationGroup(
            Rect position,
            ref float currentY,
            SerializedProperty property,
            string title,
            string foldoutKey,
            string enabledField,
            string minField,
            string startField,
            string maxField,
            string modeField,
            string growthRateField,
            string sineCycleDurationField)
        {
            float groupHeight = GetLoopModulationGroupHeight(
                property,
                foldoutKey,
                minField,
                startField,
                maxField,
                modeField,
                growthRateField,
                sineCycleDurationField);
            Rect groupRect = new(position.x, currentY, position.width, groupHeight);
            GUI.Box(groupRect, GUIContent.none, EditorStyles.helpBox);

            bool expanded = GetLoopModulationFoldoutState(property, foldoutKey);
            Rect foldoutRect = new(groupRect.x + 5f, groupRect.y + 2f, groupRect.width - 80f, 18f);
            bool newExpanded = EditorGUI.Foldout(foldoutRect, expanded, title, true, EditorStyles.foldout);
            if (newExpanded != expanded)
                SetLoopModulationFoldoutState(property, foldoutKey, newExpanded);

            SerializedProperty enabled = property.FindPropertyRelative(enabledField);
            Rect enabledRect = new(groupRect.xMax - 72f, groupRect.y + 2f, 66f, 18f);
            EditorGUI.BeginChangeCheck();
            bool newEnabled = EditorGUI.ToggleLeft(enabledRect, "Enabled", enabled.boolValue);
            if (EditorGUI.EndChangeCheck())
                enabled.boolValue = newEnabled;

            if (expanded)
            {
                float spacing = EditorGUIUtility.standardVerticalSpacing;
                float y = groupRect.y + 22f;
                SerializedProperty min = property.FindPropertyRelative(minField);
                SerializedProperty start = property.FindPropertyRelative(startField);
                SerializedProperty max = property.FindPropertyRelative(maxField);
                SerializedProperty mode = property.FindPropertyRelative(modeField);
                SerializedProperty growthRate = property.FindPropertyRelative(growthRateField);
                SerializedProperty sineCycleDuration = property.FindPropertyRelative(sineCycleDurationField);
                DrawLoopModulationField(groupRect, ref y, min, spacing);
                DrawLoopModulationField(groupRect, ref y, start, spacing);
                DrawLoopModulationField(groupRect, ref y, max, spacing);
                DrawLoopModulationField(groupRect, ref y, mode, spacing);
                bool isSineWave = mode.enumValueIndex == (int)SoundLoopModulationMode.SineWave;
                DrawLoopModulationField(
                    groupRect,
                    ref y,
                    isSineWave ? sineCycleDuration : growthRate,
                    spacing,
                    new GUIContent(isSineWave ? "Cycle Duration (seconds)" : "Growth Rate (multiplier/sec)"));

                UnityObjectKey previewKey = GetLoopingPreviewDurationKey(property);
                bool isPreviewing = enabled.boolValue &&
                    EditorAudioPreviewer.IsPlaying &&
                    EditorAudioPreviewer.CurrentLoopingPreviewKey.Equals(previewKey);
                DrawLoopModulationGraph(
                    groupRect,
                    ref y,
                    title,
                    min.floatValue,
                    start.floatValue,
                    max.floatValue,
                    (SoundLoopModulationMode)mode.enumValueIndex,
                    growthRate.floatValue,
                    sineCycleDuration.floatValue,
                    GetLoopingPreviewDuration(property),
                    isPreviewing ? EditorAudioPreviewer.CurrentTime : 0f,
                    isPreviewing,
                    spacing);
            }

            currentY += groupHeight + EditorGUIUtility.standardVerticalSpacing;
        }

        private static void DrawLoopModulationField(
            Rect groupRect,
            ref float y,
            SerializedProperty field,
            float spacing,
            GUIContent label = null)
        {
            if (field == null) return;

            float fieldHeight = GetSoundBaseFieldHeight(field);
            Rect fieldRect = new(groupRect.x + 10f, y, groupRect.width - 20f, fieldHeight);
            if (label == null)
                EditorGUI.PropertyField(fieldRect, field, true);
            else
                EditorGUI.PropertyField(fieldRect, field, label, true);
            y += fieldHeight + spacing;
        }

        private static void DrawLoopModulationGraph(
            Rect groupRect,
            ref float y,
            string label,
            float minValue,
            float startValue,
            float maxValue,
            SoundLoopModulationMode mode,
            float growthRate,
            float sineCycleDuration,
            float previewDuration,
            float previewTime,
            bool isPreviewing,
            float spacing)
        {
            float lowerBound = Mathf.Min(minValue, maxValue);
            float upperBound = Mathf.Max(minValue, maxValue);
            float clampedStart = Mathf.Clamp(startValue, lowerBound, upperBound);
            float range = upperBound - lowerBound;
            float rate = Mathf.Max(0f, growthRate);
            float cycleDuration = Mathf.Max(0.01f, sineCycleDuration);
            float timeToMax = rate > 0f ? (upperBound - clampedStart) / rate : 0f;
            float graphDuration = previewDuration > 0f
                ? previewDuration
                : mode == SoundLoopModulationMode.SineWave
                    ? cycleDuration
                    : Mathf.Max(timeToMax * 1.25f, 1f);
            Rect graphRect = new(
                groupRect.x + 10f,
                y,
                groupRect.width - 20f,
                LoopModulationGraphHeight);
            GUI.Box(graphRect, GUIContent.none, EditorStyles.helpBox);
            EditorGUI.LabelField(
                new Rect(graphRect.x + 5f, graphRect.y + 2f, graphRect.width - 10f, 14f),
                new GUIContent(
                    mode == SoundLoopModulationMode.SineWave
                        ? $"{label} Sine: {lowerBound:G3} -> {clampedStart:G3} -> {upperBound:G3}"
                        : $"{label}: {lowerBound:G3} -> {clampedStart:G3} -> {upperBound:G3}",
                    $"Minimum: {lowerBound:R}; Start: {clampedStart:R}; Maximum: {upperBound:R}"),
                EditorStyles.miniBoldLabel);

            Rect plotRect = new(
                graphRect.x + 6f,
                graphRect.y + 16f,
                Mathf.Max(1f, graphRect.width - 12f),
                graphRect.height - 30f);
            EditorGUI.LabelField(
                new Rect(plotRect.x, plotRect.yMax, 30f, 12f),
                "0s",
                EditorStyles.miniLabel);
            EditorGUI.LabelField(
                new Rect(plotRect.xMax - 40f, plotRect.yMax, 40f, 12f),
                $"{graphDuration:G3}s",
                EditorStyles.miniLabel);

            Color previousColor = Handles.color;
            Handles.BeginGUI();
            Handles.color = EditorGUIUtility.isProSkin
                ? new Color(0.65f, 0.65f, 0.65f, 0.7f)
                : new Color(0.3f, 0.3f, 0.3f, 0.7f);
            Handles.DrawAAPolyLine(
                1f,
                new Vector3(plotRect.xMin, plotRect.yMin, 0f),
                new Vector3(plotRect.xMax, plotRect.yMin, 0f));
            Handles.DrawAAPolyLine(
                1f,
                new Vector3(plotRect.xMin, plotRect.yMax, 0f),
                new Vector3(plotRect.xMax, plotRect.yMax, 0f));
            Handles.color = EditorGUIUtility.isProSkin
                ? new Color(0.4f, 0.8f, 1f)
                : new Color(0.1f, 0.35f, 0.8f);

            Vector3[] points = new Vector3[24];
            for (int i = 0; i < points.Length; i++)
            {
                float normalizedTime = i / (float)(points.Length - 1);
                float time = normalizedTime * graphDuration;
                float value = EvaluateModulationValue(
                    mode,
                    lowerBound,
                    clampedStart,
                    upperBound,
                    rate,
                    cycleDuration,
                    time);
                float normalizedValue = range > 0f ? Mathf.Clamp01((value - lowerBound) / range) : 0f;
                points[i] = new Vector3(
                    Mathf.Lerp(plotRect.xMin, plotRect.xMax, normalizedTime),
                    Mathf.Lerp(plotRect.yMax, plotRect.yMin, normalizedValue),
                    0f);
            }
            Handles.DrawAAPolyLine(2f, points);

            if (isPreviewing)
            {
                float previewProgress = Mathf.Clamp01(previewTime / graphDuration);
                float previewValue = EvaluateModulationValue(
                    mode,
                    lowerBound,
                    clampedStart,
                    upperBound,
                    rate,
                    cycleDuration,
                    previewTime);
                float normalizedValue = range > 0f
                    ? Mathf.Clamp01((previewValue - lowerBound) / range)
                    : 0f;
                Vector3 previewPoint = new(
                    Mathf.Lerp(plotRect.xMin, plotRect.xMax, previewProgress),
                    Mathf.Lerp(plotRect.yMax, plotRect.yMin, normalizedValue),
                    0f);
                Handles.color = EditorGUIUtility.isProSkin
                    ? new Color(1f, 0.75f, 0.25f)
                    : new Color(0.85f, 0.35f, 0.05f);
                Handles.DrawSolidDisc(previewPoint, Vector3.forward, 3f);
            }

            Handles.color = previousColor;
            Handles.EndGUI();
            y += LoopModulationGraphHeight + spacing;
        }

        private static float EvaluateModulationValue(
            SoundLoopModulationMode mode,
            float lowerBound,
            float startValue,
            float upperBound,
            float growthRate,
            float sineCycleDuration,
            float elapsed)
        {
            if (mode == SoundLoopModulationMode.SineWave)
            {
                if (upperBound <= lowerBound)
                    return lowerBound;

                float startProgress = (startValue - lowerBound) / (upperBound - lowerBound);
                float startPhase = Mathf.Asin(startProgress * 2f - 1f);
                float phase = startPhase + (Mathf.PI * 2f * elapsed / sineCycleDuration);
                float sineProgress = 0.5f + 0.5f * Mathf.Sin(phase);
                return Mathf.Lerp(lowerBound, upperBound, sineProgress);
            }

            return Mathf.Min(upperBound, startValue + elapsed * growthRate);
        }

        private void DrawLoopingEffectField(
            Rect position,
            ref float currentY,
            SerializedProperty effect,
            string label,
            float spacing)
        {
            if (effect == null) return;

            float height = GetSoundBaseFieldHeight(effect);
            Rect rect = new(position.x, currentY, position.width, height);
            EditorGUI.PropertyField(rect, effect, new GUIContent(label), true);
            currentY += height + spacing;
        }

        private void TriggerPreview(SerializedProperty property, bool use3DSettings = false, bool useSoundPropertyBindings = false)
        {
            if (IsLoopingSound(property))
            {
                TriggerLoopingPreview(
                    property,
                    use3DSettings,
                    GetLoopingPreviewDuration(property),
                    useSoundPropertyBindings);
                return;
            }

            var soundProp = property.FindPropertyRelative(Sound);
            if (soundProp == null || soundProp.objectReferenceValue == null) return;

            var mod = soundProp.objectReferenceValue as SoundModificationBase;
            if (mod == null) return;

            float baseVol = property.FindPropertyRelative(Volume)?.floatValue ?? 1f;
            float basePitch = property.FindPropertyRelative(Pitch)?.floatValue ?? 1f;

            baseVol = GetPreviewParameter(property, Volume, baseVol);
            basePitch = GetPreviewParameter(property, Pitch, basePitch);

            Transform targetTransform = null;
            
            if (use3DSettings)
            {
                if (property.serializedObject.targetObject is Component targetComponent)
                {
                    targetTransform = targetComponent.transform;
                }
            }

            if (useSoundPropertyBindings)
            {
                SoundBase soundBase = GetPropertyValue(property) as SoundBase;
                Dictionary<SoundParameterBinding, float> previewInputs = CollectPreviewBindingInputs(property, soundBase);
                EditorAudioPreviewer.PlayPreviewWithBindings(
                    mod,
                    baseVol,
                    basePitch,
                    targetTransform,
                    use3DSettings ? property : null,
                    GetPreviewPlaybackSettings(property, baseVol, basePitch),
                    soundBase != null ? soundBase.parameterBindings : null,
                    previewInputs);
                return;
            }

            EditorAudioPreviewer.PlayPreview(mod, baseVol, basePitch, targetTransform, use3DSettings ? property : null);
        }

        private static SoundBasePlaybackSettings GetPreviewPlaybackSettings(
            SerializedProperty property,
            float volume,
            float pitch)
        {
            return new SoundBasePlaybackSettings
            {
                volume = volume,
                pitch = pitch,
                panStereo = property.FindPropertyRelative("panStereo")?.floatValue ?? 0f,
                spatialBlend = property.FindPropertyRelative("spatialBlend")?.floatValue ?? 0f,
                reverbZoneMix = property.FindPropertyRelative("reverbZoneMix")?.floatValue ?? 1f,
                prio = property.FindPropertyRelative(Prio)?.intValue ?? 128,
                dopplerLevel = property.FindPropertyRelative("dopplerLevel")?.floatValue ?? 1f,
                spread = property.FindPropertyRelative("spread")?.floatValue ?? 0f,
                minDist = property.FindPropertyRelative("minDist")?.floatValue ?? 1f,
                maxDist = property.FindPropertyRelative("maxDist")?.floatValue ?? 500f
            };
        }

        internal static Dictionary<SoundParameterBinding, float> CollectPreviewBindingInputs(
            SerializedProperty soundBaseProperty,
            SoundBase soundBase)
        {
            Dictionary<SoundParameterBinding, float> inputs = new();
            if (soundBase == null)
                return inputs;

            SerializedProperty parameterBindings = soundBaseProperty.FindPropertyRelative(ParameterBindings);
            for (int i = 0; soundBase.parameterBindings != null && i < soundBase.parameterBindings.Count; i++)
            {
                if (parameterBindings == null || i >= parameterBindings.arraySize)
                    break;

                SoundParameterBinding binding = soundBase.parameterBindings[i];
                if (binding != null)
                    inputs[binding] = SoundParameterBindingDrawer.GetPreviewInputForBinding(
                        parameterBindings.GetArrayElementAtIndex(i));
            }

            foreach (InheritedBindingProperty inherited in CollectInheritedBindings(soundBaseProperty))
            {
                if (inherited.Binding != null)
                    inputs[inherited.Binding] = SoundParameterBindingDrawer.GetPreviewInputForBinding(inherited.Property);
            }

            return inputs;
        }

        internal static Dictionary<SoundParameterBinding, float> CollectPreviewBindingInputs(
            SoundModificationBase sound)
        {
            Dictionary<SoundParameterBinding, float> inputs = new();
            List<InheritedBindingProperty> bindings = new();
            CollectInheritedBindings(sound, bindings, new HashSet<UnityObjectIdentity>());
            foreach (InheritedBindingProperty inherited in bindings)
            {
                if (inherited.Binding != null)
                    inputs[inherited.Binding] = SoundParameterBindingDrawer.GetPreviewInputForBinding(inherited.Property);
            }

            return inputs;
        }

        private static Dictionary<SoundParameterBinding, float> CollectLoopingPreviewBindingInputs(
            SerializedProperty property,
            SoundBase soundBase)
        {
            Dictionary<SoundParameterBinding, float> inputs =
                CollectPreviewBindingInputs(property, soundBase);
            AddPreviewBindingInputs(inputs, property.FindPropertyRelative(StartSound));
            AddPreviewBindingInputs(inputs, property.FindPropertyRelative(EndSound));
            return inputs;
        }

        private static void AddPreviewBindingInputs(
            Dictionary<SoundParameterBinding, float> inputs,
            SerializedProperty soundBaseProperty)
        {
            SoundBase soundBase = GetPropertyValue(soundBaseProperty) as SoundBase;
            foreach (KeyValuePair<SoundParameterBinding, float> input in
                     CollectPreviewBindingInputs(soundBaseProperty, soundBase))
            {
                inputs[input.Key] = input.Value;
            }
        }

        internal static object GetPropertyValue(SerializedProperty property)
        {
            object value = property.serializedObject.targetObject;
            string path = property.propertyPath.Replace(".Array.data[", "[");

            foreach (string element in path.Split('.'))
            {
                int indexStart = element.IndexOf('[');
                string memberName = indexStart >= 0 ? element.Substring(0, indexStart) : element;
                if (!string.IsNullOrEmpty(memberName))
                    value = GetFieldValue(value, memberName);

                while (indexStart >= 0)
                {
                    int indexEnd = element.IndexOf(']', indexStart);
                    if (indexEnd < 0 || !(value is IList list))
                        return null;

                    if (!int.TryParse(element.Substring(indexStart + 1, indexEnd - indexStart - 1), out int index) ||
                        index < 0 || index >= list.Count)
                        return null;

                    value = list[index];
                    indexStart = element.IndexOf('[', indexEnd);
                }

                if (value == null)
                    return null;
            }

            return value;
        }

        private static object GetFieldValue(object source, string fieldName)
        {
            if (source == null)
                return null;

            for (System.Type type = source.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(
                    fieldName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field.GetValue(source);
            }

            return null;
        }

        private void TriggerLoopingPreview(
            SerializedProperty property,
            bool use3DSettings,
            float duration,
            bool useSoundPropertyBindings)
        {
            GetPreviewSettings(property.FindPropertyRelative("startSound"), out var startSound, out float startVolume, out float startPitch);
            GetPreviewSettings(property, out var loopingSound, out float loopingVolume, out float loopingPitch);
            GetPreviewSettings(property.FindPropertyRelative("endSound"), out var endSound, out float endVolume, out float endPitch);
            float enterTransitionDuration = property.FindPropertyRelative("enterTransitionDuration")?.floatValue ?? 0f;
            float exitTransitionDuration = property.FindPropertyRelative("exitTransitionDuration")?.floatValue ?? 0f;
            bool modulateLoopVolume = property.FindPropertyRelative(ModulateLoopVolume)?.boolValue ?? false;
            float minLoopVolumeMultiplier = property.FindPropertyRelative(MinLoopVolumeMultiplier)?.floatValue ?? 1f;
            float startLoopVolumeMultiplier = property.FindPropertyRelative(StartLoopVolumeMultiplier)?.floatValue ?? 1f;
            float maxLoopVolumeMultiplier = property.FindPropertyRelative(MaxLoopVolumeMultiplier)?.floatValue ?? 1f;
            SoundLoopModulationMode loopVolumeMode =
                (SoundLoopModulationMode)(property.FindPropertyRelative(LoopVolumeModulationMode)?.enumValueIndex ?? 0);
            float loopVolumeGrowthRate = property.FindPropertyRelative(LoopVolumeGrowthRate)?.floatValue ?? 0.2f;
            float loopVolumeSineCycleDuration = property.FindPropertyRelative(LoopVolumeSineCycleDuration)?.floatValue ?? 2f;
            bool modulateLoopPitch = property.FindPropertyRelative(ModulateLoopPitch)?.boolValue ?? false;
            float minLoopPitchMultiplier = property.FindPropertyRelative(MinLoopPitchMultiplier)?.floatValue ?? 1f;
            float startLoopPitchMultiplier = property.FindPropertyRelative(StartLoopPitchMultiplier)?.floatValue ?? 1f;
            float maxLoopPitchMultiplier = property.FindPropertyRelative(MaxLoopPitchMultiplier)?.floatValue ?? 1f;
            SoundLoopModulationMode loopPitchMode =
                (SoundLoopModulationMode)(property.FindPropertyRelative(LoopPitchModulationMode)?.enumValueIndex ?? 0);
            float loopPitchGrowthRate = property.FindPropertyRelative(LoopPitchGrowthRate)?.floatValue ?? 0.2f;
            float loopPitchSineCycleDuration = property.FindPropertyRelative(LoopPitchSineCycleDuration)?.floatValue ?? 2f;

            Transform targetTransform = null;
            if (use3DSettings && property.serializedObject.targetObject is Component targetComponent)
                targetTransform = targetComponent.transform;
            SoundBase soundBase = GetPropertyValue(property) as SoundBase;
            SoundBase startSoundBase = GetPropertyValue(property.FindPropertyRelative(StartSound)) as SoundBase;
            SoundBase endSoundBase = GetPropertyValue(property.FindPropertyRelative(EndSound)) as SoundBase;

            EditorAudioPreviewer.PlayLoopingPreview(
                property.serializedObject.targetObject,
                startSound, startVolume, startPitch,
                loopingSound, loopingVolume, loopingPitch,
                endSound, endVolume, endPitch,
                duration,
                enterTransitionDuration,
                exitTransitionDuration,
                modulateLoopVolume,
                minLoopVolumeMultiplier,
                startLoopVolumeMultiplier,
                maxLoopVolumeMultiplier,
                loopVolumeMode,
                loopVolumeGrowthRate,
                loopVolumeSineCycleDuration,
                modulateLoopPitch,
                minLoopPitchMultiplier,
                startLoopPitchMultiplier,
                maxLoopPitchMultiplier,
                loopPitchMode,
                loopPitchGrowthRate,
                loopPitchSineCycleDuration,
                targetTransform,
                use3DSettings ? property : null,
                GetLoopingPreviewDurationKey(property),
                useSoundPropertyBindings
                    ? GetPreviewPlaybackSettings(
                        property,
                        property.FindPropertyRelative(Volume)?.floatValue ?? 1f,
                        property.FindPropertyRelative(Pitch)?.floatValue ?? 1f)
                    : null,
                useSoundPropertyBindings && soundBase != null ? soundBase.parameterBindings : null,
                useSoundPropertyBindings ? CollectLoopingPreviewBindingInputs(property, soundBase) : null,
                useSoundPropertyBindings ? startSoundBase?.parameterBindings : null,
                useSoundPropertyBindings ? endSoundBase?.parameterBindings : null);
        }

        private static void GetPreviewSettings(SerializedProperty soundBaseProperty, out SoundModificationBase sound, out float volume, out float pitch)
        {
            sound = null;
            volume = 1f;
            pitch = 1f;
            if (soundBaseProperty == null) return;

            var soundProperty = soundBaseProperty.FindPropertyRelative(Sound);
            sound = soundProperty != null ? soundProperty.objectReferenceValue as SoundModificationBase : null;
            volume = soundBaseProperty.FindPropertyRelative(Volume)?.floatValue ?? 1f;
            pitch = soundBaseProperty.FindPropertyRelative(Pitch)?.floatValue ?? 1f;

            volume = GetPreviewParameter(soundBaseProperty, Volume, volume);
            pitch = GetPreviewParameter(soundBaseProperty, Pitch, pitch);
        }

        private static float GetPreviewParameter(SerializedProperty soundBaseProperty, string parameterName, float constantValue)
        {
            SerializedProperty randomization = soundBaseProperty.FindPropertyRelative($"{parameterName}Randomization");
            if (randomization == null) return constantValue;

            SerializedProperty mode = randomization.FindPropertyRelative("mode");
            if (mode == null || mode.enumValueIndex != (int)SoundParameterMode.RandomBetween)
                return constantValue;

            return Random.Range(
                randomization.FindPropertyRelative(Min).floatValue,
                randomization.FindPropertyRelative(Max).floatValue);
        }

        private static UnityObjectKey GetWaveformFoldoutKey(SerializedProperty property)
        {
            return new UnityObjectKey(
                UnityObjectIdentity.GetKey(property.serializedObject.targetObject),
                property.propertyPath);
        }

        private static bool HasWaveformSound(SerializedProperty property)
        {
            if (IsLoopingSound(property))
            {
                return property.FindPropertyRelative(Sound)?.objectReferenceValue != null ||
                       property.FindPropertyRelative(StartSound)?.FindPropertyRelative(Sound)?.objectReferenceValue != null ||
                       property.FindPropertyRelative(EndSound)?.FindPropertyRelative(Sound)?.objectReferenceValue != null;
            }

            return property.FindPropertyRelative(Sound)?.objectReferenceValue != null;
        }

        private float GetWaveformPreviewHeight(SerializedProperty property)
        {
            if (!HasWaveformSound(property))
                return 0f;

            float height = WaveformHeaderHeight + 8f;
            if (!_waveformFoldouts.TryGetValue(GetWaveformFoldoutKey(property), out bool expanded) || !expanded)
                return height;

            List<PlayableClipData> clips = CollectWaveformPreviewClips(property);
            if (clips.Count == 0)
                return height + EditorGUIUtility.singleLineHeight + 4f;

            AssignWaveformTracks(clips, out int trackCount);
            return height + 18f + (trackCount * WaveformTrackHeight) + 4f;
        }

        private void DrawPreviewWaveform(Rect position, ref float currentY, SerializedProperty property)
        {
            float previewHeight = GetWaveformPreviewHeight(property);
            if (previewHeight <= 0f)
                return;

            Rect boxRect = EditorGUI.IndentedRect(new Rect(position.x, currentY, position.width, previewHeight));
            GUI.Box(boxRect, GUIContent.none, EditorStyles.helpBox);

            UnityObjectKey foldoutKey = GetWaveformFoldoutKey(property);
            if (!_waveformFoldouts.TryGetValue(foldoutKey, out bool expanded))
                expanded = false;

            Rect headerRect = new(
                boxRect.x + 5f,
                boxRect.y + 2f,
                boxRect.width - 10f,
                WaveformHeaderHeight);
            bool isMatchingPreview = IsMatchingWaveformPreview(property);
            Rect foldoutRect = headerRect;
            if (isMatchingPreview)
            {
                const float previewControlWidth = 65f;
                foldoutRect.width -= previewControlWidth + 4f;
                Rect previewControlRect = new(
                    headerRect.xMax - previewControlWidth,
                    headerRect.y,
                    previewControlWidth,
                    headerRect.height);
                Color previousBackgroundColor = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.8f, 0.4f);
                if (GUI.Button(
                        previewControlRect,
                        EditorAudioPreviewer.IsPaused ? "Resume" : "Pause",
                        EditorStyles.miniButton))
                {
                    if (EditorAudioPreviewer.IsPaused)
                        EditorAudioPreviewer.ResumePreview();
                    else
                        EditorAudioPreviewer.PausePreview();
                }
                GUI.backgroundColor = previousBackgroundColor;
            }

            bool newExpanded = EditorGUI.Foldout(
                foldoutRect,
                expanded,
                "Preview Waveform",
                true,
                EditorStyles.foldout);
            if (newExpanded != expanded)
                _waveformFoldouts[foldoutKey] = newExpanded;

            if (newExpanded)
            {
                List<PlayableClipData> clips = CollectWaveformPreviewClips(property);
                if (clips.Count == 0)
                {
                    EditorGUI.LabelField(
                        new Rect(boxRect.x + 8f, headerRect.yMax, boxRect.width - 16f, EditorGUIUtility.singleLineHeight),
                        "No playable clips.",
                        EditorStyles.miniLabel);
                }
                else
                {
                    List<int> tracks = AssignWaveformTracks(clips, out int trackCount);
                    Rect rulerRect = new(
                        boxRect.x + 6f,
                        headerRect.yMax + 1f,
                        boxRect.width - 12f,
                        16f);
                    Rect waveformRect = new(
                        rulerRect.x,
                        rulerRect.yMax,
                        rulerRect.width,
                        trackCount * WaveformTrackHeight);
                    Rect timelineRect = new(
                        rulerRect.x,
                        rulerRect.y,
                        rulerRect.width,
                        rulerRect.height + waveformRect.height);

                    float timelineStart = 0f;
                    float timelineEnd = 0.05f;
                    foreach (PlayableClipData clip in clips)
                    {
                        if (clip.Clip == null)
                            continue;

                        float pitch = Mathf.Max(0.001f, clip.Pitch);
                        float fullStart = clip.Delay - clip.StartOffset / pitch;
                        float fullDuration = clip.Clip.length / pitch;
                        timelineStart = Mathf.Min(timelineStart, fullStart);
                        timelineEnd = Mathf.Max(timelineEnd, fullStart + fullDuration);
                    }

                    DrawWaveformRuler(rulerRect, timelineStart, timelineEnd);
                    EditorGUI.DrawRect(waveformRect, new Color(0.12f, 0.12f, 0.12f, 1f));

                    float timelineDuration = Mathf.Max(0.05f, timelineEnd - timelineStart);
                    float pixelsPerSecond = waveformRect.width / timelineDuration;
                    GUI.BeginGroup(waveformRect);
                    for (int i = 0; i < clips.Count; i++)
                    {
                        DrawWaveformClip(
                            clips[i],
                            tracks[i],
                            waveformRect.width,
                            pixelsPerSecond,
                            timelineStart);
                    }
                    GUI.EndGroup();

                    DrawWaveformPlayhead(timelineRect, timelineStart, timelineEnd, property);
                    HandleWaveformScrubbing(timelineRect, timelineStart, timelineEnd, property, foldoutKey);
                }
            }

            currentY += previewHeight + EditorGUIUtility.standardVerticalSpacing;
        }

        private static void DrawWaveformPlayhead(
            Rect timelineRect,
            float timelineStart,
            float timelineEnd,
            SerializedProperty property)
        {
            if (!IsMatchingWaveformPreview(property))
                return;

            float duration = Mathf.Max(0.05f, timelineEnd - timelineStart);
            float normalizedTime = (EditorAudioPreviewer.CurrentTime - timelineStart) / duration;
            if (normalizedTime < 0f || normalizedTime > 1f)
                return;

            float playheadX = timelineRect.x + normalizedTime * timelineRect.width;
            Color playheadColor = new(1f, 0.25f, 0.25f, 1f);
            EditorGUI.DrawRect(
                new Rect(playheadX - 1f, timelineRect.y, 2f, timelineRect.height),
                playheadColor);
            Handles.color = playheadColor;
            Handles.DrawAAConvexPolygon(
                new Vector3(playheadX - 5f, timelineRect.y),
                new Vector3(playheadX + 5f, timelineRect.y),
                new Vector3(playheadX, timelineRect.y + 8f));
        }

        private void HandleWaveformScrubbing(
            Rect timelineRect,
            float timelineStart,
            float timelineEnd,
            SerializedProperty property,
            UnityObjectKey waveformKey)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown &&
                currentEvent.button == 0 &&
                timelineRect.Contains(currentEvent.mousePosition))
            {
                _draggingWaveformKey = waveformKey;
                SeekWaveformToMouse(
                    currentEvent.mousePosition.x,
                    timelineRect,
                    timelineStart,
                    timelineEnd,
                    property);
                currentEvent.Use();
            }
            else if (currentEvent.type == EventType.MouseDrag &&
                     _draggingWaveformKey.Equals(waveformKey))
            {
                SeekWaveformToMouse(
                    currentEvent.mousePosition.x,
                    timelineRect,
                    timelineStart,
                    timelineEnd,
                    property);
                currentEvent.Use();
            }
            else if (currentEvent.type == EventType.MouseUp &&
                     currentEvent.button == 0 &&
                     _draggingWaveformKey.Equals(waveformKey))
            {
                _draggingWaveformKey = default;
                currentEvent.Use();
            }
        }

        private void SeekWaveformToMouse(
            float mouseX,
            Rect timelineRect,
            float timelineStart,
            float timelineEnd,
            SerializedProperty property)
        {
            if (!IsMatchingWaveformPreview(property))
            {
                TriggerPreview(property);
                if (!EditorAudioPreviewer.IsPlaying)
                    return;
                EditorAudioPreviewer.PausePreview();
            }
            else if (!EditorAudioPreviewer.IsPaused)
            {
                EditorAudioPreviewer.PausePreview();
            }

            float normalizedTime = Mathf.Clamp01((mouseX - timelineRect.x) / timelineRect.width);
            float seekTime = Mathf.Lerp(timelineStart, timelineEnd, normalizedTime);
            EditorAudioPreviewer.Seek(seekTime);
        }

        private static bool IsMatchingWaveformPreview(SerializedProperty property)
        {
            if (!EditorAudioPreviewer.IsPlaying)
                return false;

            if (IsLoopingSound(property))
            {
                return EditorAudioPreviewer.CurrentLoopingPreviewKey.Equals(
                    GetLoopingPreviewDurationKey(property));
            }

            SoundBase soundBase = GetPropertyValue(property) as SoundBase;
            return soundBase != null && EditorAudioPreviewer.CurrentTarget == soundBase.sound;
        }

        private static void DrawWaveformRuler(Rect rulerRect, float timelineStart, float timelineEnd)
        {
            EditorGUI.DrawRect(rulerRect, new Color(0.18f, 0.18f, 0.18f, 1f));
            float duration = Mathf.Max(0.05f, timelineEnd - timelineStart);
            float pixelsPerSecond = rulerRect.width / duration;
            float interval = Mathf.Max(1f, SoundModificationEditor.GetNiceRulerInterval(38f / Mathf.Max(0.001f, pixelsPerSecond)));
            float firstTick = Mathf.Ceil(timelineStart / interval) * interval;

            GUIStyle labelStyle = new(EditorStyles.miniLabel)
            {
                fontSize = 9,
                normal = { textColor = new Color(0.7f, 0.7f, 0.7f) }
            };

            for (float time = firstTick; time <= timelineEnd; time += interval)
            {
                float x = rulerRect.x + ((time - timelineStart) / duration * rulerRect.width);
                EditorGUI.DrawRect(
                    new Rect(x, rulerRect.yMax - 5f, 1f, 5f),
                    new Color(0.6f, 0.6f, 0.6f, 1f));
                string label = $"{Mathf.RoundToInt(time)}s";
                Vector2 labelSize = labelStyle.CalcSize(new GUIContent(label));
                GUI.Label(
                    new Rect(Mathf.Clamp(x - labelSize.x * 0.5f, rulerRect.x, rulerRect.xMax - labelSize.x),
                        rulerRect.y,
                        labelSize.x,
                        labelSize.y),
                    label,
                    labelStyle);
            }
        }

        private static void DrawWaveformClip(
            PlayableClipData clipData,
            int track,
            float timelineWidth,
            float pixelsPerSecond,
            float timelineStart)
        {
            if (clipData.Clip == null)
                return;

            float pitch = Mathf.Max(0.001f, clipData.Pitch);
            float fullDuration = clipData.Clip.length / pitch;
            float trueStart = clipData.Delay - clipData.StartOffset / pitch;
            float blockX = (trueStart - timelineStart) * pixelsPerSecond;
            float blockWidth = fullDuration * pixelsPerSecond;
            float trackY = track * WaveformTrackHeight;
            Rect fullRect = new(blockX, trackY, blockWidth, WaveformTrackHeight - 2f);
            float gain = Mathf.Max(0f, clipData.Volume);
            if (clipData.Filters != null && clipData.Filters.enableDistortion)
                gain += clipData.Filters.distortionLevel;

            int textureWidth = Mathf.Clamp(Mathf.CeilToInt(fullRect.width), 64, 2048);
            int textureHeight = 128;
            Color waveformColor = new(0.4f, 0.8f, 1f, 0.8f);
            Texture2D texture = SoundModificationEditor.GetWaveformTexture(
                clipData.Clip,
                textureWidth,
                textureHeight,
                waveformColor,
                new Color(0f, 0f, 0f, 0f),
                gain);
            if (texture != null && gain > 0f)
                GUI.DrawTexture(fullRect, texture, ScaleMode.StretchToFill);

            if (clipData.Filters != null && clipData.Filters.enableEcho && texture != null)
            {
                float echoDelay = clipData.Filters.echoDelay / 1000f;
                int bounces = Mathf.Clamp(Mathf.RoundToInt(clipData.Filters.echoDecayRatio * 5f), 1, 5);
                for (int echo = 1; echo <= bounces; echo++)
                {
                    float echoX = blockX + echoDelay * echo * pixelsPerSecond;
                    Rect echoRect = new(echoX, trackY, blockWidth, WaveformTrackHeight - 2f);
                    GUI.color = new Color(1f, 1f, 1f, 0.4f * Mathf.Pow(clipData.Filters.echoDecayRatio, echo));
                    GUI.DrawTexture(echoRect, texture, ScaleMode.StretchToFill);
                }
                GUI.color = Color.white;
            }

            float activeStart = (clipData.Delay - timelineStart) * pixelsPerSecond;
            float activeDuration = (clipData.Clip.length - clipData.StartOffset - clipData.EndOffset) / pitch;
            float activeEnd = activeStart + activeDuration * pixelsPerSecond;
            EditorGUI.DrawRect(
                new Rect(blockX, trackY, Mathf.Max(0f, activeStart - blockX), WaveformTrackHeight - 2f),
                new Color(0f, 0f, 0f, 0.6f));
            EditorGUI.DrawRect(
                new Rect(activeEnd, trackY, Mathf.Max(0f, blockX + blockWidth - activeEnd), WaveformTrackHeight - 2f),
                new Color(0f, 0f, 0f, 0.6f));

            SoundModificationEditor.DrawPreviewFadeEnvelope(
                fullRect,
                trueStart,
                fullDuration,
                clipData.FadeEnvelopes);

            if (fullRect.width > 48f)
                GUI.Label(new Rect(fullRect.x + 3f, fullRect.y + 1f, fullRect.width - 6f, 16f), clipData.Clip.name, EditorStyles.miniBoldLabel);
        }

        private static List<int> AssignWaveformTracks(List<PlayableClipData> clips, out int trackCount)
        {
            List<int> tracks = new();
            List<int> clipOrder = new();
            List<float> trackEndTimes = new();
            for (int i = 0; i < clips.Count; i++)
            {
                tracks.Add(0);
                clipOrder.Add(i);
            }

            clipOrder.Sort((leftIndex, rightIndex) =>
            {
                float leftStart = GetWaveformClipStart(clips[leftIndex]);
                float rightStart = GetWaveformClipStart(clips[rightIndex]);
                int startOrder = leftStart.CompareTo(rightStart);
                return startOrder != 0 ? startOrder : leftIndex.CompareTo(rightIndex);
            });

            foreach (int clipIndex in clipOrder)
            {
                PlayableClipData clip = clips[clipIndex];
                float pitch = Mathf.Max(0.001f, clip.Pitch);
                float start = GetWaveformClipStart(clip);
                float end = start + clip.Clip.length / pitch;
                int track = -1;
                for (int i = 0; i < trackEndTimes.Count; i++)
                {
                    if (start >= trackEndTimes[i])
                    {
                        track = i;
                        trackEndTimes[i] = end;
                        break;
                    }
                }

                if (track < 0)
                {
                    track = trackEndTimes.Count;
                    trackEndTimes.Add(end);
                }
                tracks[clipIndex] = track;
            }

            trackCount = Mathf.Max(1, trackEndTimes.Count);
            return tracks;
        }

        private static float GetWaveformClipStart(PlayableClipData clip)
        {
            float pitch = Mathf.Max(0.001f, clip.Pitch);
            return clip.Delay - clip.StartOffset / pitch;
        }

        private static List<PlayableClipData> CollectWaveformPreviewClips(SerializedProperty property)
        {
            List<PlayableClipData> clips = new();
            SoundBase rootSoundBase = GetPropertyValue(property) as SoundBase;
            if (rootSoundBase == null)
                return clips;

            if (rootSoundBase is SoundEffectLooping)
            {
                float loopEndTime = GetLoopingPreviewDuration(property);
                SerializedProperty startProperty = property.FindPropertyRelative(StartSound);
                SerializedProperty loopProperty = property;
                SerializedProperty endProperty = property.FindPropertyRelative(EndSound);

                AppendWaveformPhase(clips, startProperty, property, rootSoundBase, 0f, loopEndTime);

                List<PlayableClipData> loopTemplate = CollectWaveformPhase(loopProperty, property, rootSoundBase);
                if (GetWaveformSequenceDuration(loopTemplate) > 0f)
                {
                    float loopStart = 0f;
                    int iterations = 0;
                    while (loopStart < loopEndTime && iterations < 256)
                    {
                        float volumeModulation = GetLoopModulationMultiplier(
                            property,
                            ModulateLoopVolume,
                            MinLoopVolumeMultiplier,
                            StartLoopVolumeMultiplier,
                            MaxLoopVolumeMultiplier,
                            LoopVolumeModulationMode,
                            LoopVolumeGrowthRate,
                            LoopVolumeSineCycleDuration,
                            loopStart);
                        float pitchModulation = GetLoopModulationMultiplier(
                            property,
                            ModulateLoopPitch,
                            MinLoopPitchMultiplier,
                            StartLoopPitchMultiplier,
                            MaxLoopPitchMultiplier,
                            LoopPitchModulationMode,
                            LoopPitchGrowthRate,
                            LoopPitchSineCycleDuration,
                            loopStart);
                        float loopSequenceDuration =
                            GetWaveformSequenceDuration(loopTemplate, pitchModulation);
                        if (loopSequenceDuration <= 0f)
                            break;

                        foreach (PlayableClipData template in loopTemplate)
                        {
                            PlayableClipData repeatedClip = template;
                            repeatedClip.Volume *= volumeModulation;
                            repeatedClip.Pitch *= pitchModulation;
                            repeatedClip.FadeEnvelopes = null;
                            int previousClipCount = clips.Count;
                            AddScheduledWaveformClip(clips, repeatedClip, loopStart, loopEndTime);
                            if (clips.Count > previousClipCount)
                            {
                                PlayableClipData scheduledClip = clips[clips.Count - 1];
                                scheduledClip.FadeEnvelopes ??= new List<SoundFadeEnvelope>();
                                AddLoopTransitionEnvelopes(
                                    scheduledClip.FadeEnvelopes,
                                    loopEndTime,
                                    property.FindPropertyRelative(EnterTransitionDuration).floatValue,
                                    property.FindPropertyRelative(ExitTransitionDuration).floatValue);
                                clips[clips.Count - 1] = scheduledClip;
                            }
                        }

                        loopStart += loopSequenceDuration;
                        iterations++;
                    }
                }

                AppendWaveformPhase(clips, endProperty, property, rootSoundBase, loopEndTime, float.PositiveInfinity);
                return clips;
            }

            if (rootSoundBase is SoundEffect soundEffect && soundEffect.loop)
            {
                List<PlayableClipData> loopTemplate = CollectWaveformPhase(property, property, rootSoundBase);
                float loopDuration = GetWaveformSequenceDuration(loopTemplate);
                float previewDuration = GetLoopingPreviewDuration(property);
                if (loopDuration > 0f)
                {
                    int iterations = 0;
                    for (float loopStart = 0f; loopStart < previewDuration && iterations < 256; loopStart += loopDuration, iterations++)
                    {
                        foreach (PlayableClipData template in loopTemplate)
                            AddScheduledWaveformClip(clips, template, loopStart, previewDuration);
                    }
                }
                return clips;
            }

            AppendWaveformPhase(
                clips,
                property,
                property,
                rootSoundBase,
                0f,
                float.PositiveInfinity);
            return clips;
        }

        private static void AppendWaveformPhase(
            List<PlayableClipData> destination,
            SerializedProperty phaseProperty,
            SerializedProperty rootProperty,
            SoundBase rootSoundBase,
            float phaseStart,
            float phaseEnd)
        {
            List<PlayableClipData> phaseClips = CollectWaveformPhase(phaseProperty, rootProperty, rootSoundBase);
            foreach (PlayableClipData clip in phaseClips)
                AddScheduledWaveformClip(destination, clip, phaseStart, phaseEnd);
        }

        private static List<PlayableClipData> CollectWaveformPhase(
            SerializedProperty phaseProperty,
            SerializedProperty rootProperty,
            SoundBase rootSoundBase)
        {
            List<PlayableClipData> clips = new();
            if (phaseProperty == null)
                return clips;

            GetWaveformPreviewSettings(phaseProperty, out SoundModificationBase sound, out float volume, out float pitch);
            if (sound == null)
                return clips;

            sound.CollectPlayableClips(clips, volume, pitch, 0f);
            SoundBase phaseSoundBase = GetPropertyValue(phaseProperty) as SoundBase;
            Dictionary<SoundParameterBinding, float> previewInputs = CollectPreviewBindingInputs(rootProperty, rootSoundBase);
            if (phaseSoundBase != null && phaseSoundBase != rootSoundBase)
            {
                foreach (KeyValuePair<SoundParameterBinding, float> input in CollectPreviewBindingInputs(phaseProperty, phaseSoundBase))
                    previewInputs[input.Key] = input.Value;
            }

            for (int i = 0; i < clips.Count; i++)
            {
                PlayableClipData clip = clips[i];
                float volumeMultiplier = 1f;
                float pitchMultiplier = 1f;
                AccumulateWaveformBindings(rootSoundBase.parameterBindings, previewInputs, ref volumeMultiplier, ref pitchMultiplier);
                if (phaseSoundBase != null && phaseSoundBase != rootSoundBase)
                    AccumulateWaveformBindings(phaseSoundBase.parameterBindings, previewInputs, ref volumeMultiplier, ref pitchMultiplier);
                AccumulateWaveformBindings(clip.ParameterBindings, previewInputs, ref volumeMultiplier, ref pitchMultiplier);
                clip.Volume *= volumeMultiplier;
                clip.Pitch *= pitchMultiplier;
                clips[i] = clip;
            }

            return clips;
        }

        private static void GetWaveformPreviewSettings(
            SerializedProperty property,
            out SoundModificationBase sound,
            out float volume,
            out float pitch)
        {
            sound = property.FindPropertyRelative(Sound)?.objectReferenceValue as SoundModificationBase;
            volume = GetWaveformPreviewParameter(property, Volume);
            pitch = GetWaveformPreviewParameter(property, Pitch);
        }

        private static float GetWaveformPreviewParameter(SerializedProperty property, string parameterName)
        {
            float value = property.FindPropertyRelative(parameterName)?.floatValue ?? 1f;
            SerializedProperty randomization = property.FindPropertyRelative($"{parameterName}Randomization");
            SerializedProperty mode = randomization?.FindPropertyRelative("mode");
            if (mode == null || mode.enumValueIndex != (int)SoundParameterMode.RandomBetween)
                return value;

            SerializedProperty min = randomization.FindPropertyRelative(Min);
            SerializedProperty max = randomization.FindPropertyRelative(Max);
            return (min.floatValue + max.floatValue) * 0.5f;
        }

        private static void AccumulateWaveformBindings(
            IEnumerable<SoundParameterBinding> bindings,
            IReadOnlyDictionary<SoundParameterBinding, float> previewInputs,
            ref float volumeMultiplier,
            ref float pitchMultiplier)
        {
            if (bindings == null)
                return;

            foreach (SoundParameterBinding binding in bindings)
            {
                if (binding == null || binding.parameter == null)
                    continue;

                float input = previewInputs != null && previewInputs.TryGetValue(binding, out float previewInput)
                    ? previewInput
                    : binding.parameter.CurrentValue;
                float value = binding.Evaluate(input);
                if (binding.target == SoundParameterTarget.VolumeMultiplier)
                    volumeMultiplier *= value;
                else if (binding.target == SoundParameterTarget.PitchMultiplier)
                    pitchMultiplier *= value;
            }
        }

        private static void AddScheduledWaveformClip(
            List<PlayableClipData> destination,
            PlayableClipData clip,
            float startTime,
            float endTime)
        {
            if (clip.Clip == null)
                return;

            clip.Delay += startTime;
            if (clip.Delay >= endTime)
                return;

            if (clip.FadeEnvelopes != null)
            {
                clip.FadeEnvelopes = new List<SoundFadeEnvelope>(clip.FadeEnvelopes);
                ShiftFadeEnvelopes(clip.FadeEnvelopes, startTime);
            }

            float pitch = Mathf.Max(0.001f, clip.Pitch);
            float currentDuration = (clip.Clip.length - clip.StartOffset - clip.EndOffset) / pitch;
            float remainingDuration = endTime - clip.Delay;
            if (!float.IsPositiveInfinity(endTime) && currentDuration > remainingDuration)
                clip.EndOffset = Mathf.Min(
                    clip.Clip.length - clip.StartOffset,
                    clip.EndOffset + (currentDuration - remainingDuration) * pitch);

            destination.Add(clip);
        }

        private static void ShiftFadeEnvelopes(List<SoundFadeEnvelope> envelopes, float timeOffset)
        {
            for (int i = 0; i < envelopes.Count; i++)
            {
                SoundFadeEnvelope envelope = envelopes[i];
                envelope.StartTime += timeOffset;
                envelope.EndTime += timeOffset;
                envelopes[i] = envelope;
            }
        }

        private static float GetWaveformSequenceDuration(
            List<PlayableClipData> clips,
            float pitchMultiplier = 1f)
        {
            float duration = 0f;
            foreach (PlayableClipData clip in clips)
            {
                if (clip.Clip == null)
                    continue;

                float clipDuration = (clip.Clip.length - clip.StartOffset - clip.EndOffset) /
                                     Mathf.Max(0.001f, clip.Pitch * pitchMultiplier);
                duration = Mathf.Max(duration, clip.Delay + clipDuration);
            }
            return duration;
        }

        private static float GetLoopModulationMultiplier(
            SerializedProperty property,
            string enabledField,
            string minField,
            string startField,
            string maxField,
            string modeField,
            string growthField,
            string sineDurationField,
            float elapsed)
        {
            if (!property.FindPropertyRelative(enabledField).boolValue)
                return 1f;

            float minValue = property.FindPropertyRelative(minField).floatValue;
            float startValue = property.FindPropertyRelative(startField).floatValue;
            float maxValue = property.FindPropertyRelative(maxField).floatValue;
            SoundLoopModulationMode mode = (SoundLoopModulationMode)property.FindPropertyRelative(modeField).enumValueIndex;
            float lower = Mathf.Min(minValue, maxValue);
            float upper = Mathf.Max(minValue, maxValue);
            float initial = Mathf.Clamp(startValue, lower, upper);

            if (mode == SoundLoopModulationMode.SineWave)
            {
                if (upper <= lower)
                    return lower;

                float progress = (initial - lower) / (upper - lower);
                float phase = Mathf.Asin(progress * 2f - 1f) +
                              Mathf.PI * 2f * elapsed /
                              Mathf.Max(0.01f, property.FindPropertyRelative(sineDurationField).floatValue);
                return Mathf.Lerp(lower, upper, 0.5f + 0.5f * Mathf.Sin(phase));
            }

            return Mathf.Min(
                upper,
                initial + elapsed * Mathf.Max(0f, property.FindPropertyRelative(growthField).floatValue));
        }

        private static void AddLoopTransitionEnvelopes(
            List<SoundFadeEnvelope> envelopes,
            float loopEndTime,
            float fadeInDuration,
            float fadeOutDuration)
        {
            if (loopEndTime <= 0f || (fadeInDuration <= 0f && fadeOutDuration <= 0f))
                return;

            envelopes.Add(new SoundFadeEnvelope
            {
                StartTime = 0f,
                EndTime = loopEndTime,
                FadeIn = new SoundFadeSettings
                {
                    enabled = fadeInDuration > 0f,
                    duration = fadeInDuration,
                    curve = _loopTransitionFadeInCurve
                },
                FadeOut = new SoundFadeSettings
                {
                    enabled = fadeOutDuration > 0f,
                    duration = fadeOutDuration,
                    curve = _loopTransitionFadeOutCurve
                }
            });
        }

        private static void DrawSoundBaseField(Rect rect, SerializedProperty soundBaseProperty, SerializedProperty field)
        {
            if (!IsRandomizableField(field.name))
            {
                EditorGUI.PropertyField(rect, field, true);
                return;
            }

            SerializedProperty randomization = soundBaseProperty.FindPropertyRelative($"{field.name}Randomization");
            if (randomization == null)
            {
                EditorGUI.PropertyField(rect, field, true);
                return;
            }

            SerializedProperty mode = randomization.FindPropertyRelative("mode");
            if (mode.enumValueIndex == (int)SoundParameterMode.Constant)
            {
                EditorGUI.PropertyField(rect, field, true);
            }
            else
            {
                int previousIndentLevel = EditorGUI.indentLevel;
                Rect contentRect = EditorGUI.IndentedRect(rect);
                EditorGUI.indentLevel = 0;
                try
                {
                    float propertyLabelWidth = Mathf.Min(EditorGUIUtility.labelWidth, contentRect.width * 0.4f);
                    Rect propertyLabelRect = new(
                        contentRect.x,
                        contentRect.y,
                        propertyLabelWidth,
                        contentRect.height);
                    Rect valuesRect = new(
                        propertyLabelRect.xMax,
                        contentRect.y,
                        contentRect.width - propertyLabelWidth,
                        contentRect.height);
                    const float rangeLabelWidth = 30f;
                    const float gap = 6f;
                    float inputWidth = (valuesRect.width - (rangeLabelWidth * 2f) - gap) * 0.5f;
                    Rect minLabelRect = new(valuesRect.x, valuesRect.y, rangeLabelWidth, valuesRect.height);
                    Rect minRect = new(valuesRect.x + rangeLabelWidth, valuesRect.y, inputWidth, valuesRect.height);
                    Rect maxLabelRect = new(minRect.xMax + gap, valuesRect.y, rangeLabelWidth, valuesRect.height);
                    Rect maxRect = new(maxLabelRect.xMax, valuesRect.y, inputWidth, valuesRect.height);

                    SerializedProperty min = randomization.FindPropertyRelative(Min);
                    SerializedProperty max = randomization.FindPropertyRelative(Max);
                    EditorGUI.BeginProperty(propertyLabelRect, GUIContent.none, field);
                    EditorGUI.LabelField(propertyLabelRect, field.displayName);
                    EditorGUI.EndProperty();
                    EditorGUI.LabelField(minLabelRect, "Min", EditorStyles.miniLabel);
                    EditorGUI.LabelField(maxLabelRect, "Max", EditorStyles.miniLabel);
                    EditorGUI.BeginProperty(minRect, GUIContent.none, min);
                    min.floatValue = EditorGUI.FloatField(minRect, min.floatValue);
                    EditorGUI.EndProperty();
                    EditorGUI.BeginProperty(maxRect, GUIContent.none, max);
                    max.floatValue = EditorGUI.FloatField(maxRect, max.floatValue);
                    EditorGUI.EndProperty();
                }
                finally
                {
                    EditorGUI.indentLevel = previousIndentLevel;
                }
            }
        }

        private static void DrawPreferredMixerGroupField(
            Rect rect,
            SerializedProperty soundBaseProperty,
            SerializedProperty field)
        {
            SoundModificationBase sound = soundBaseProperty.FindPropertyRelative(Sound)?.objectReferenceValue as SoundModificationBase;
            UnityEngine.Audio.AudioMixerGroup preferredMixerGroup = sound != null
                ? sound.GetAudioInfo().DominantMixerGroup
                : null;

            EditorGUI.ObjectField(
                rect,
                new GUIContent(field.displayName, "Resolved preferred mixer group for the assigned sound."),
                preferredMixerGroup,
                typeof(UnityEngine.Audio.AudioMixerGroup),
                false);
        }

        private static void AddRandomizationMenuItems(GenericMenu menu, SerializedProperty property)
        {
            if (property == null) return;

            string propertyPath = property.propertyPath;
            const string randomizationSuffix = "Randomization";
            int randomizationIndex = propertyPath.IndexOf(randomizationSuffix, System.StringComparison.Ordinal);
            string parameterPath;
            string randomizationPath;
            if (randomizationIndex >= 0)
            {
                int randomizationPathEnd = randomizationIndex + randomizationSuffix.Length;
                randomizationPath = propertyPath.Substring(0, randomizationPathEnd);
                parameterPath = propertyPath.Substring(0, randomizationIndex);
                parameterPath = parameterPath.TrimEnd('.');
            }
            else
            {
                parameterPath = propertyPath;
                randomizationPath = parameterPath + "Randomization";
            }

            int parameterPathStart = parameterPath.LastIndexOf('.');
            string parameterName = parameterPathStart < 0
                ? parameterPath
                : parameterPath.Substring(parameterPathStart + 1);
            if (!IsRandomizableField(parameterName)) return;

            SerializedProperty randomization = property.serializedObject.FindProperty(randomizationPath);
            SerializedProperty mode = randomization?.FindPropertyRelative("mode");
            if (mode == null) return;

            SerializedObject serializedObject = property.serializedObject;
            string modePath = mode.propertyPath;
            menu.AddItem(new GUIContent("Constant"), mode.enumValueIndex == (int)SoundParameterMode.Constant, () =>
            {
                SetRandomizationMode(serializedObject, modePath, SoundParameterMode.Constant);
            });
            menu.AddItem(new GUIContent("Random Between Min and Max"), mode.enumValueIndex == (int)SoundParameterMode.RandomBetween, () =>
            {
                SetRandomizationMode(serializedObject, modePath, SoundParameterMode.RandomBetween);
            });
        }

        private static void SetRandomizationMode(SerializedObject serializedObject, string modePath, SoundParameterMode value)
        {
            serializedObject.Update();
            SerializedProperty mode = serializedObject.FindProperty(modePath);
            if (mode == null) return;

            mode.enumValueIndex = (int)value;
            serializedObject.ApplyModifiedProperties();
        }

        private static float GetSoundBaseFieldHeight(SerializedProperty field)
        {
            return EditorGUI.GetPropertyHeight(field, true);
        }

        private static float GetParameterBindingsBoxHeight(
            SerializedProperty parameterBindings,
            SerializedProperty soundBaseProperty)
        {
            List<InheritedBindingProperty> inheritedBindings = CollectInheritedBindings(soundBaseProperty);
            if (parameterBindings == null && inheritedBindings.Count == 0)
                return 0f;

            float contentHeight = parameterBindings != null
                ? GetSoundBaseFieldHeight(parameterBindings) + EditorGUIUtility.standardVerticalSpacing
                : 0f;
            if (inheritedBindings.Count > 0)
            {
                contentHeight += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
                foreach (InheritedBindingProperty binding in inheritedBindings)
                    contentHeight += GetSoundBaseFieldHeight(binding.Property) + EditorGUIUtility.standardVerticalSpacing;
            }

            return contentHeight + 8f;
        }

        private static bool HasBoundSoundProperties(SerializedProperty soundBaseProperty)
        {
            SerializedProperty parameterBindings = soundBaseProperty.FindPropertyRelative(ParameterBindings);
            if (parameterBindings != null && parameterBindings.isArray)
            {
                for (int i = 0; i < parameterBindings.arraySize; i++)
                {
                    SerializedProperty parameter = parameterBindings
                        .GetArrayElementAtIndex(i)
                        .FindPropertyRelative("parameter");
                    if (parameter != null && parameter.objectReferenceValue != null)
                        return true;
                }
            }

            foreach (InheritedBindingProperty inherited in CollectInheritedBindings(soundBaseProperty))
            {
                SerializedProperty parameter = inherited.Property.FindPropertyRelative("parameter");
                if (parameter != null && parameter.objectReferenceValue != null)
                    return true;
            }

            return false;
        }

        private static void DrawParameterBindingsBox(
            Rect position,
            ref float currentY,
            SerializedProperty parameterBindings,
            SerializedProperty soundBaseProperty)
        {
            List<InheritedBindingProperty> inheritedBindings = CollectInheritedBindings(soundBaseProperty);
            if (parameterBindings == null && inheritedBindings.Count == 0)
                return;

            float contentHeight = parameterBindings != null
                ? GetSoundBaseFieldHeight(parameterBindings) + EditorGUIUtility.standardVerticalSpacing
                : 0f;
            if (inheritedBindings.Count > 0)
            {
                contentHeight += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
                foreach (InheritedBindingProperty binding in inheritedBindings)
                    contentHeight += GetSoundBaseFieldHeight(binding.Property) + EditorGUIUtility.standardVerticalSpacing;
            }

            float boxHeight = contentHeight + 8f;
            Rect boxRect = new(position.x, currentY, position.width, boxHeight);
            GUI.Box(boxRect, GUIContent.none, EditorStyles.helpBox);
            float innerY = boxRect.y + 4f;

            if (parameterBindings != null)
            {
                float propertyHeight = GetSoundBaseFieldHeight(parameterBindings);
                Rect propertyRect = new(boxRect.x + 6f, innerY, boxRect.width - 12f, propertyHeight);
                EditorGUI.PropertyField(propertyRect, parameterBindings, new GUIContent("Sound Property Bindings"), true);
                innerY += propertyHeight + EditorGUIUtility.standardVerticalSpacing;
            }

            if (inheritedBindings.Count > 0)
            {
                EditorGUI.LabelField(
                    new Rect(boxRect.x + 10f, innerY, boxRect.width - 20f, EditorGUIUtility.singleLineHeight),
                    "Inherited",
                    EditorStyles.boldLabel);
                innerY += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

                foreach (InheritedBindingProperty binding in inheritedBindings)
                {
                    float propertyHeight = GetSoundBaseFieldHeight(binding.Property);
                    Rect propertyRect = new(boxRect.x + 10f, innerY, boxRect.width - 20f, propertyHeight);
                    SoundParameterBindingDrawer.DrawReadOnly(
                        propertyRect,
                        binding.Property,
                        new GUIContent($"Inherited from {binding.SourceName}"));
                    innerY += propertyHeight + EditorGUIUtility.standardVerticalSpacing;
                }
            }

            currentY += boxHeight + EditorGUIUtility.standardVerticalSpacing;
        }

        private static List<InheritedBindingProperty> CollectInheritedBindings(SerializedProperty soundBaseProperty)
        {
            List<InheritedBindingProperty> bindings = new();
            SerializedProperty soundProperty = soundBaseProperty.FindPropertyRelative(Sound);
            if (soundProperty?.objectReferenceValue is SoundModificationBase sound)
            {
                CollectInheritedBindings(sound, bindings, new HashSet<UnityObjectIdentity>());
            }

            return bindings;
        }

        private static void CollectInheritedBindings(
            SoundModificationBase sound,
            List<InheritedBindingProperty> bindings,
            HashSet<UnityObjectIdentity> visited)
        {
            if (sound == null || !visited.Add(UnityObjectIdentity.GetKey(sound)))
                return;

            SerializedObject serializedSound = new(sound);
            serializedSound.Update();
            SerializedProperty parameterBindings = serializedSound.FindProperty(ParameterBindings);
            if (parameterBindings != null && parameterBindings.isArray)
            {
                for (int i = 0; i < parameterBindings.arraySize; i++)
                {
                    bindings.Add(new InheritedBindingProperty
                    {
                        SerializedObject = serializedSound,
                        Property = parameterBindings.GetArrayElementAtIndex(i).Copy(),
                        SourceName = sound.name,
                        Binding = sound.parameterBindings != null && i < sound.parameterBindings.Count
                            ? sound.parameterBindings[i]
                            : null
                    });
                }
            }

            SerializedProperty iterator = serializedSound.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = true;
                if (iterator.propertyType == SerializedPropertyType.ObjectReference &&
                    iterator.objectReferenceValue is SoundModificationBase childSound)
                {
                    CollectInheritedBindings(childSound, bindings, visited);
                }
            }
        }

        private static bool IsRandomizableField(string fieldName)
        {
            return fieldName == Volume ||
                   fieldName == Pitch ||
                   fieldName == "panStereo" ||
                   fieldName == "spatialBlend" ||
                   fieldName == "reverbZoneMix" ||
                   fieldName == Prio ||
                   fieldName == "dopplerLevel" ||
                   fieldName == "spread" ||
                   fieldName == "minDist" ||
                   fieldName == "maxDist";
        }

        private static bool IsLoopingSound(SerializedProperty property)
        {
            return property.type.Contains(nameof(SoundEffectLooping));
        }

        private static UnityObjectKey GetLoopingPreviewDurationKey(SerializedProperty property)
        {
            return new UnityObjectKey(
                UnityObjectIdentity.GetKey(property.serializedObject.targetObject),
                property.propertyPath);
        }

        private static float GetLoopingPreviewDuration(SerializedProperty property)
        {
            UnityObjectKey key = GetLoopingPreviewDurationKey(property);
            return _loopingPreviewDurations.TryGetValue(key, out float duration) ? duration : 3f;
        }

        private static void SetLoopingPreviewDuration(SerializedProperty property, float duration)
        {
            _loopingPreviewDurations[GetLoopingPreviewDurationKey(property)] = duration;
        }
    }

    [CustomPropertyDrawer(typeof(SoundParameterBinding))]
    public class SoundParameterBindingDrawer : PropertyDrawer
    {
        private static readonly Dictionary<UnityObjectKey, float> _previewInputs = new();
        private static readonly Vector3[] _curvePoints = new Vector3[65];
        private const float GraphHeight = 190f;

        private readonly struct CurveBounds
        {
            public readonly float MinTime;
            public readonly float MaxTime;
            public readonly float MinValue;
            public readonly float MaxValue;

            public CurveBounds(float minTime, float maxTime, float minValue, float maxValue)
            {
                MinTime = minTime;
                MaxTime = maxTime;
                MinValue = minValue;
                MaxValue = maxValue;
            }
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!property.isExpanded)
                return EditorGUIUtility.singleLineHeight;

            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float height = EditorGUIUtility.singleLineHeight + spacing;
            height += GetChildHeight(property, "parameter") + spacing;
            height += GetChildHeight(property, "target") + spacing;
            height += EditorGUIUtility.singleLineHeight + spacing + GraphHeight + spacing;
            height += GetChildHeight(property, "mapping") + spacing;
            height += GetChildHeight(property, "transitionDuration") + spacing;
            height += EditorGUIUtility.singleLineHeight;
            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            DrawBinding(position, property, label, false);
        }

        public static void DrawReadOnly(Rect position, SerializedProperty property, GUIContent label)
        {
            DrawBinding(position, property, label, true);
        }

        private static void DrawBinding(Rect position, SerializedProperty property, GUIContent label, bool readOnly)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect foldoutRect = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(
                foldoutRect,
                property.isExpanded,
                GetBindingFoldoutLabel(property, label),
                true,
                EditorStyles.foldout);
            if (!property.isExpanded)
            {
                EditorGUI.EndProperty();
                return;
            }

            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float currentY = position.y + EditorGUIUtility.singleLineHeight + spacing;
            SerializedProperty parameter = property.FindPropertyRelative("parameter");
            SerializedProperty target = property.FindPropertyRelative("target");
            SerializedProperty mapping = property.FindPropertyRelative("mapping");

            EditorGUI.indentLevel++;
            DrawProperty(position, ref currentY, parameter, "Parameter", spacing, readOnly);
            DrawProperty(position, ref currentY, target, "Target", spacing, readOnly);
            EditorGUI.LabelField(
                new Rect(position.x, currentY, position.width, EditorGUIUtility.singleLineHeight),
                "Mapping Curve",
                EditorStyles.boldLabel);
            currentY += EditorGUIUtility.singleLineHeight + spacing;
            DrawCurveGraph(position, ref currentY, mapping, parameter);
            DrawProperty(position, ref currentY, mapping, "Edit Curve", spacing, readOnly);
            DrawProperty(
                position,
                ref currentY,
                property.FindPropertyRelative("transitionDuration"),
                "Transition Duration",
                spacing,
                readOnly);

            if (mapping != null)
                DrawPreview(position, ref currentY, property, parameter, target, mapping);

            EditorGUI.indentLevel--;
            EditorGUI.EndProperty();
        }

        private static GUIContent GetBindingFoldoutLabel(SerializedProperty property, GUIContent label)
        {
            SerializedProperty parameter = property.FindPropertyRelative("parameter");
            SerializedProperty target = property.FindPropertyRelative("target");
            string parameterName = parameter != null && parameter.objectReferenceValue != null
                ? parameter.objectReferenceValue.name
                : label.text;
            string targetName = target != null &&
                                target.enumValueIndex >= 0 &&
                                target.enumValueIndex < target.enumDisplayNames.Length
                ? target.enumDisplayNames[target.enumValueIndex]
                : "Target";
            string prefix = label.text.StartsWith("Inherited from ")
                ? label.text
                : "Sound Property Binding";

            return new GUIContent($"{prefix} - {parameterName} ({targetName})");
        }

        private static void DrawCurveGraph(
            Rect position,
            ref float currentY,
            SerializedProperty mapping,
            SerializedProperty parameter)
        {
            Rect frame = new(position.x, currentY, position.width, GraphHeight);
            GUI.Box(frame, GUIContent.none, EditorStyles.helpBox);
            Rect graphRect = new(
                frame.x + 42f,
                frame.y + 8f,
                Mathf.Max(1f, frame.width - 50f),
                frame.height - 30f);

            AnimationCurve curve = mapping != null ? mapping.animationCurveValue : null;
            AnimationCurve displayCurve = curve != null && curve.length > 0
                ? curve
                : AnimationCurve.Linear(0f, 1f, 1f, 1f);
            CurveBounds bounds = GetCurveBounds(displayCurve);
            UnityObjectKey graphKey = mapping != null && mapping.serializedObject.targetObject != null
                ? new UnityObjectKey(
                    UnityObjectIdentity.GetKey(mapping.serializedObject.targetObject),
                    mapping.propertyPath)
                : default;

            EditorGUI.DrawRect(graphRect, new Color(0.12f, 0.12f, 0.12f));
            DrawCurveGraphContents(graphRect, displayCurve, bounds, parameter, graphKey);
            currentY += GraphHeight + EditorGUIUtility.standardVerticalSpacing;
        }

        private static void DrawCurveGraphContents(
            Rect graphRect,
            AnimationCurve curve,
            CurveBounds bounds,
            SerializedProperty parameter,
            UnityObjectKey graphKey)
        {
            float previewInput = GetPreviewInput(parameter, graphKey, bounds.MinTime, bounds.MaxTime);
            float previewOutput = curve.Evaluate(previewInput);
            Vector3 previewPoint = CurveToGraphPoint(graphRect, bounds, previewInput, previewOutput);

            Handles.BeginGUI();
            Color previousColor = Handles.color;
            if (Event.current.type == EventType.Repaint)
            {
                Handles.color = new Color(0.35f, 0.35f, 0.35f);
                for (int i = 0; i <= 4; i++)
                {
                    float fraction = i / 4f;
                    float x = Mathf.Lerp(graphRect.xMin, graphRect.xMax, fraction);
                    float y = Mathf.Lerp(graphRect.yMax, graphRect.yMin, fraction);
                    Handles.DrawLine(new Vector3(x, graphRect.yMin), new Vector3(x, graphRect.yMax));
                    Handles.DrawLine(new Vector3(graphRect.xMin, y), new Vector3(graphRect.xMax, y));
                }

                for (int i = 0; i < _curvePoints.Length; i++)
                {
                    float time = Mathf.Lerp(bounds.MinTime, bounds.MaxTime, i / (float)(_curvePoints.Length - 1));
                    _curvePoints[i] = CurveToGraphPoint(graphRect, bounds, time, curve.Evaluate(time));
                }

                Handles.color = new Color(0.3f, 0.85f, 1f);
                Handles.DrawAAPolyLine(2f, _curvePoints);

                Handles.color = new Color(1f, 0.78f, 0.2f);
                Handles.DrawDottedLine(
                    new Vector3(graphRect.xMin, previewPoint.y),
                    new Vector3(graphRect.xMax, previewPoint.y),
                    4f);
                Handles.DrawSolidDisc(previewPoint, Vector3.forward, 4f);

                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    Vector3 point = CurveToGraphPoint(graphRect, bounds, keys[i].time, keys[i].value);
                    Handles.color = Color.white;
                    Handles.DrawSolidDisc(point, Vector3.forward, 3.5f);
                }
            }

            Handles.color = previousColor;
            Handles.EndGUI();

            const float valueLabelWidth = 54f;
            const float valueLabelHeight = 16f;
            Rect valueLabelRect = new(
                Mathf.Clamp(previewPoint.x - valueLabelWidth * 0.5f, graphRect.xMin, graphRect.xMax - valueLabelWidth),
                Mathf.Max(graphRect.yMin, previewPoint.y - valueLabelHeight - 2f),
                valueLabelWidth,
                valueLabelHeight);
            EditorGUI.DrawRect(valueLabelRect, new Color(0.08f, 0.08f, 0.08f, 0.9f));
            EditorGUI.LabelField(valueLabelRect, previewOutput.ToString("0.###"), EditorStyles.centeredGreyMiniLabel);

            GUI.Label(
                new Rect(graphRect.xMin - 40f, graphRect.yMin - 4f, 38f, 16f),
                bounds.MaxValue.ToString("0.##"),
                EditorStyles.miniLabel);
            GUI.Label(
                new Rect(graphRect.xMin - 40f, graphRect.yMax - 12f, 38f, 16f),
                bounds.MinValue.ToString("0.##"),
                EditorStyles.miniLabel);
            GUI.Label(
                new Rect(graphRect.xMin, graphRect.yMax + 2f, 55f, 16f),
                bounds.MinTime.ToString("0.##"),
                EditorStyles.miniLabel);
            GUI.Label(
                new Rect(graphRect.xMax - 55f, graphRect.yMax + 2f, 55f, 16f),
                bounds.MaxTime.ToString("0.##"),
                EditorStyles.miniLabel);
        }

        private static CurveBounds GetCurveBounds(AnimationCurve curve)
        {
            Keyframe[] keys = curve.keys;
            float minTime = keys.Length > 0 ? keys[0].time : 0f;
            float maxTime = keys.Length > 1 ? keys[keys.Length - 1].time : minTime + 1f;
            if (maxTime - minTime < 0.001f)
                maxTime = minTime + 1f;

            float minValue = float.PositiveInfinity;
            float maxValue = float.NegativeInfinity;
            for (int i = 0; i <= 64; i++)
            {
                float value = curve.Evaluate(Mathf.Lerp(minTime, maxTime, i / 64f));
                minValue = Mathf.Min(minValue, value);
                maxValue = Mathf.Max(maxValue, value);
            }
            foreach (Keyframe key in keys)
            {
                minValue = Mathf.Min(minValue, key.value);
                maxValue = Mathf.Max(maxValue, key.value);
            }

            float padding = maxValue - minValue;
            padding = padding < 0.001f
                ? Mathf.Max(0.5f, Mathf.Abs(minValue) * 0.1f)
                : padding * 0.1f;
            return new CurveBounds(minTime, maxTime, minValue - padding, maxValue + padding);
        }

        private static Vector3 CurveToGraphPoint(Rect graphRect, CurveBounds bounds, float time, float value)
        {
            float x = Mathf.Lerp(graphRect.xMin, graphRect.xMax, Mathf.InverseLerp(bounds.MinTime, bounds.MaxTime, time));
            float y = Mathf.Lerp(graphRect.yMax, graphRect.yMin, Mathf.InverseLerp(bounds.MinValue, bounds.MaxValue, value));
            return new Vector3(x, y);
        }

        private static float GetPreviewInput(SerializedProperty parameter, UnityObjectKey graphKey, float minValue, float maxValue)
        {
            UnityObjectKey key = parameter != null && parameter.serializedObject.targetObject != null
                ? GetPreviewInputKey(parameter)
                : graphKey;
            float initialValue = parameter != null && parameter.objectReferenceValue is SoundParameter soundParameter
                ? soundParameter.CurrentValue
                : minValue;
            if (!_previewInputs.TryGetValue(key, out float previewInput))
                previewInput = initialValue;
            return Mathf.Clamp(previewInput, minValue, maxValue);
        }

        private static UnityObjectKey GetPreviewInputKey(SerializedProperty parameter)
        {
            return new UnityObjectKey(
                UnityObjectIdentity.GetKey(parameter.serializedObject.targetObject),
                parameter.propertyPath);
        }

        private static float GetChildHeight(SerializedProperty property, string childName)
        {
            SerializedProperty child = property.FindPropertyRelative(childName);
            return child == null ? EditorGUIUtility.singleLineHeight : EditorGUI.GetPropertyHeight(child, true);
        }

        private static void DrawProperty(
            Rect position,
            ref float currentY,
            SerializedProperty property,
            string label,
            float spacing,
            bool readOnly = false)
        {
            if (property == null) return;

            float height = EditorGUI.GetPropertyHeight(property, true);
            Rect rect = new(position.x, currentY, position.width, height);
            if (readOnly)
                EditorGUI.BeginDisabledGroup(true);
            EditorGUI.PropertyField(rect, property, new GUIContent(label), true);
            if (readOnly)
                EditorGUI.EndDisabledGroup();
            currentY += height + spacing;
        }

        private static void DrawPreview(
            Rect position,
            ref float currentY,
            SerializedProperty binding,
            SerializedProperty parameter,
            SerializedProperty target,
            SerializedProperty mapping)
        {
            AnimationCurve curve = mapping.animationCurveValue;
            float minValue = 0f;
            float maxValue = 1f;
            if (curve != null && curve.length > 0)
            {
                Keyframe[] keys = curve.keys;
                minValue = keys[0].time;
                maxValue = keys[keys.Length - 1].time;
                if (maxValue <= minValue)
                    maxValue = minValue + 1f;
            }

            UnityObjectKey key = GetPreviewInputKey(parameter);
            SoundParameter soundParameter = parameter.objectReferenceValue as SoundParameter;
            float initialValue = soundParameter != null ? soundParameter.CurrentValue : minValue;
            if (!_previewInputs.TryGetValue(key, out float previewInput))
                previewInput = initialValue;
            previewInput = Mathf.Clamp(previewInput, minValue, maxValue);

            float outputWidth = 100f;
            float gap = 6f;
            float lineHeight = EditorGUIUtility.singleLineHeight;
            Rect sliderRect = new(position.x, currentY, position.width - outputWidth - gap, lineHeight);
            Rect outputRect = new(sliderRect.xMax + gap, currentY, outputWidth, lineHeight);
            EditorGUI.BeginChangeCheck();
            previewInput = EditorGUI.Slider(sliderRect, "Preview Input", previewInput, minValue, maxValue);
            if (EditorGUI.EndChangeCheck())
            {
                _previewInputs[key] = previewInput;
                if (SoundBaseDrawer.GetPropertyValue(binding) is SoundParameterBinding soundParameterBinding)
                    EditorAudioPreviewer.UpdatePreviewBindingInput(soundParameterBinding, previewInput);
            }

            float mappedValue = curve != null && curve.length > 0
                ? curve.Evaluate(Mathf.Clamp(previewInput, minValue, maxValue))
                : 1f;
            SoundParameterTarget targetType = target != null
                ? (SoundParameterTarget)target.enumValueIndex
                : SoundParameterTarget.VolumeMultiplier;
            string targetName = targetType switch
            {
                SoundParameterTarget.VolumeMultiplier => "Volume",
                SoundParameterTarget.PitchMultiplier => "Pitch",
                SoundParameterTarget.PanStereo => "Pan",
                SoundParameterTarget.SpatialBlend => "3D Blend",
                SoundParameterTarget.ReverbZoneMix => "Reverb",
                SoundParameterTarget.DopplerLevel => "Doppler",
                SoundParameterTarget.Spread => "Spread",
                SoundParameterTarget.MinDistance => "Min Distance",
                SoundParameterTarget.MaxDistance => "Max Distance",
                _ => targetType.ToString()
            };
            string output = targetType == SoundParameterTarget.VolumeMultiplier ||
                            targetType == SoundParameterTarget.PitchMultiplier
                ? $"{mappedValue:0.###}x"
                : mappedValue.ToString("0.###");
            EditorGUI.LabelField(outputRect, $"{targetName}: {output}", EditorStyles.miniLabel);
        }

        internal static float GetPreviewInputForBinding(SerializedProperty binding)
        {
            SerializedProperty parameter = binding.FindPropertyRelative("parameter");
            SerializedProperty mapping = binding.FindPropertyRelative("mapping");
            AnimationCurve curve = mapping != null ? mapping.animationCurveValue : null;

            float minValue = 0f;
            float maxValue = 1f;
            if (curve != null && curve.length > 0)
            {
                Keyframe[] keys = curve.keys;
                minValue = keys[0].time;
                maxValue = keys[keys.Length - 1].time;
                if (maxValue <= minValue)
                    maxValue = minValue + 1f;
            }

            UnityObjectKey key = parameter != null
                ? GetPreviewInputKey(parameter)
                : default;
            float initialValue = parameter != null && parameter.objectReferenceValue is SoundParameter soundParameter
                ? soundParameter.CurrentValue
                : minValue;
            if (!_previewInputs.TryGetValue(key, out float previewInput))
                previewInput = initialValue;
            return Mathf.Clamp(previewInput, minValue, maxValue);
        }
    }

    [CustomEditor(typeof(SoundParameter))]
    public class SoundParameterEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
        }
    }
}
#endif