using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Audio;
using DesertFighters.Data;
using UnityEditor;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    internal sealed class CharacterForm
    {
        private const float PREVIEW_HEIGHT = 150f;
        private const string NONE_CLASS = "None";

        private static readonly string[] CLASS_NAMES = new[] { NONE_CLASS }.Concat(Enum.GetNames(typeof(CharacterClass))).ToArray();
        private static readonly (string Label, bool Flip)[] PREVIEW_FRAMES = { ("Player (faces right)", false), ("Enemy (faces left)", true) };

        private string nameText;
        private CharacterDefinition character;
        private ArtDraft art;
        private SoundDraft sound;
        private float unitHeight;

        /// <summary>unitHeight is the standard unit height of the art catalog, for the preview.</summary>
        public string Draw(string name, CharacterDefinition character, ArtDraft art, SoundDraft sound, float unitHeight)
        {
            nameText = name;
            this.character = character;
            this.art = art;
            this.sound = sound;
            this.unitHeight = unitHeight;

            DrawFields();
            DrawArt();
            DrawSound();
            return nameText;
        }

        private void DrawFields()
        {
            EditorGUILayout.Space();
            nameText = EditorGUILayout.TextField(new GUIContent("Name (file name)", "The character's id. It is the file name, without .json."), nameText);
            character.DisplayName = EditorGUILayout.TextField("Display name", character.DisplayName);

            var classIndex = character.Class.HasValue ? (int)character.Class.Value + 1 : 0;
            classIndex = EditorGUILayout.Popup("Class", classIndex, CLASS_NAMES);
            character.Class = classIndex == 0 ? (CharacterClass?)null : (CharacterClass)(classIndex - 1);

            character.Hp = EditorGUILayout.IntField("HP", character.Hp);
            character.Atk = EditorGUILayout.IntField("ATK", character.Atk);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Abilities (they resolve in this order)", EditorStyles.boldLabel);

            for (var i = 0; i < character.Abilities.Count; i++)
            {
                if (!DrawAbility(i))
                {
                    break;
                }
            }

            if (GUILayout.Button("Add ability"))
            {
                character.Abilities.Add(new AbilityDefinition
                {
                    Trigger = TriggerType.OnBattleStart,
                    Target = new TargetDefinition { Type = TargetType.Self },
                    Effect = new EffectDefinition { Type = EffectType.Buff, Hp = 1 }
                });
            }
        }

        /// <summary>Returns false when the list changed and drawing must stop for this frame.</summary>
        private bool DrawAbility(int index)
        {
            var ability = character.Abilities[index];

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"Ability {index + 1}", EditorStyles.boldLabel);

                    using (new EditorGUI.DisabledScope(index == 0))
                    {
                        if (GUILayout.Button("Up", GUILayout.Width(40f)))
                        {
                            Swap(index, index - 1);
                            return false;
                        }
                    }

                    using (new EditorGUI.DisabledScope(index == character.Abilities.Count - 1))
                    {
                        if (GUILayout.Button("Down", GUILayout.Width(50f)))
                        {
                            Swap(index, index + 1);
                            return false;
                        }
                    }

                    if (GUILayout.Button("Remove", GUILayout.Width(60f)))
                    {
                        character.Abilities.RemoveAt(index);
                        GUI.changed = true;
                        return false;
                    }
                }

                ability.Trigger = (TriggerType)EditorGUILayout.EnumPopup("Trigger", ability.Trigger);

                var effect = (EffectType)EditorGUILayout.EnumPopup("Effect type", ability.Effect.Type);

                if (effect != ability.Effect.Type)
                {
                    ability.Effect.Type = effect;
                    OnEffectTypeChanged(ability);
                }

                var isOnDeath = ability.Trigger == TriggerType.OnDeath;
                ability.Target.Type = (TargetType)EditorGUI.EnumPopup(EditorGUILayout.GetControlRect(), new GUIContent("Target type"), ability.Target.Type, option => !(isOnDeath && (TargetType)option == TargetType.Self), false);

                if (ability.Effect.Type == EffectType.Heal)
                {
                    ability.Effect.Hp = EditorGUILayout.IntField("HP heal", ability.Effect.Hp);
                    ability.Effect.Atk = 0;
                }
                else if (ability.Effect.Type == EffectType.Push)
                {
                    ability.Effect.Position = (PushPosition)EditorGUILayout.EnumPopup("Position", ability.Effect.Position ?? PushPosition.Third);
                    ability.Effect.Hp = 0;
                    ability.Effect.Atk = 0;
                }
                else
                {
                    ability.Effect.Hp = EditorGUILayout.IntField("HP change", ability.Effect.Hp);
                    ability.Effect.Atk = EditorGUILayout.IntField("ATK change", ability.Effect.Atk);
                }

                EditorGUILayout.LabelField("Description");
                var description = EditorGUILayout.TextArea(ability.Description ?? string.Empty, EditorStyles.textArea, GUILayout.MinHeight(36f));
                ability.Description = string.IsNullOrWhiteSpace(description) ? null : description;
            }

            return true;
        }

        /// <summary>A Heal restores at least 1 hp and never touches atk; a Push has only a position; a Damage or Buff needs only an amount. This is the one rule the form repeats from the validator: which fields apply.</summary>
        private static void OnEffectTypeChanged(AbilityDefinition ability)
        {
            if (ability.Effect.Type != EffectType.Push)
            {
                ability.Effect.Position = null;
            }

            if (ability.Effect.Type == EffectType.Push)
            {
                ability.Effect.Hp = 0;
                ability.Effect.Atk = 0;
            }
            else if (ability.Effect.Type == EffectType.Heal)
            {
                ability.Effect.Hp = Math.Max(1, ability.Effect.Hp);
                ability.Effect.Atk = 0;
            }
        }

        private void Swap(int a, int b)
        {
            (character.Abilities[a], character.Abilities[b]) = (character.Abilities[b], character.Abilities[a]);
            GUI.changed = true;
        }

        private void DrawArt()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Art", EditorStyles.boldLabel);
            art.Sprite = (Sprite)EditorGUILayout.ObjectField("Sprite", art.Sprite, typeof(Sprite), false);

            using (new EditorGUI.DisabledScope(art.Sprite == null))
            {
                art.AutoFit = EditorGUILayout.Toggle(new GUIContent("Auto fit", "Scale the sprite to the standard unit height."), art.AutoFit);
                art.Scale = Mathf.Max(0.01f, EditorGUILayout.FloatField("Scale", art.Scale));
                art.Offset = EditorGUILayout.Vector2Field("Offset", art.Offset);
            }

            if (art.Sprite == null)
            {
                EditorGUILayout.HelpBox("No sprite: the character is shown as the tinted placeholder square.", MessageType.None);
                return;
            }

            DrawPreview();
        }

        private void DrawSound()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Sound", EditorStyles.boldLabel);
            DrawSoundPart("Entry", "Plays when the character is dropped into a lineup slot.", sound.Entry);
            DrawSoundPart("Death", "Plays when the character dies in a battle.", sound.Death);
        }

        private static void DrawSoundPart(string label, string tooltip, SoundPart part)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                part.Clip = (AudioClip)EditorGUILayout.ObjectField(new GUIContent(label, tooltip), part.Clip, typeof(AudioClip), false);

                using (new EditorGUI.DisabledScope(part.Clip == null))
                {
                    if (GUILayout.Button("\u25B6", GUILayout.Width(28f)))
                    {
                        CharacterSoundStore.Preview(part);
                    }
                }
            }

            using (new EditorGUI.DisabledScope(part.Clip == null))
            {
                part.Volume = EditorGUILayout.Slider("    Volume", part.Volume, 0f, CharacterSoundCatalog.MAX_VOLUME);
            }
        }

        /// <summary>Mirrors how UnitView places the body: bottom centre of the frame, then the offset.</summary>
        private void DrawPreview()
        {
            var rect = EditorGUILayout.GetControlRect(false, PREVIEW_HEIGHT + 20f);

            for (var i = 0; i < PREVIEW_FRAMES.Length; i++)
            {
                var frame = new Rect(rect.x + i * (PREVIEW_HEIGHT + 20f), rect.y + 18f, PREVIEW_HEIGHT, PREVIEW_HEIGHT);
                GUI.Label(new Rect(frame.x, rect.y, PREVIEW_HEIGHT + 10f, 18f), PREVIEW_FRAMES[i].Label, EditorStyles.miniLabel);
                EditorGUI.DrawRect(frame, new Color(0f, 0f, 0f, 0.25f));
                GUI.BeginGroup(frame);
                DrawSprite(new Rect(0f, 0f, frame.width, frame.height), PREVIEW_FRAMES[i].Flip);
                GUI.EndGroup();
            }
        }

        private void DrawSprite(Rect frame, bool flip)
        {
            var sprite = art.Sprite;
            var texture = sprite.texture;
            var bounds = sprite.bounds;
            var pixelsPerUnit = frame.height / unitHeight;
            var fit = art.AutoFit ? unitHeight / Mathf.Max(bounds.size.y, 0.0001f) : 1f;
            var scale = fit * art.Scale;

            var minX = flip ? -bounds.max.x : bounds.min.x;
            var maxX = flip ? -bounds.min.x : bounds.max.x;
            var originX = frame.center.x + art.Offset.x * pixelsPerUnit;
            var originY = frame.yMax - art.Offset.y * pixelsPerUnit;

            var target = new Rect(
                originX + minX * scale * pixelsPerUnit,
                originY - bounds.max.y * scale * pixelsPerUnit,
                (maxX - minX) * scale * pixelsPerUnit,
                bounds.size.y * scale * pixelsPerUnit);

            // textureRect throws for sprites packed in tight mode in a Sprite Atlas; add a fallback (e.g. sprite.rect when packed) once atlases are used.
            var area = sprite.textureRect;
            var uv = new Rect(area.x / texture.width, area.y / texture.height, area.width / texture.width, area.height / texture.height);

            if (flip)
            {
                uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);
            }

            GUI.DrawTextureWithTexCoords(target, texture, uv);
        }
    }
}
