using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FalseParadise.EditorTools
{
    /// <summary>
    /// Animator Controller злого гоблина (клипы из Goblin_Evil.fbx) под параметры EnemyController:
    /// float Speed, trigger Attack, trigger Hit, bool Kneeling, bool Dead, bool Spared.
    /// Пересоздаётся при каждом вызове, чтобы контроллер всегда совпадал с кодом.
    /// </summary>
    public static class GoblinAnimator
    {
        public const string ModelPath = "Assets/_Game/Art/Characters/Goblin/Goblin_Evil.fbx";
        const string ControllerPath = "Assets/_Game/Art/Characters/Goblin/Goblin.controller";
        const float RunSpeed = 2.8f; // EnemyController.moveSpeed

        [MenuItem("False Paradise/Rebuild Goblin Animator")]
        static void Menu() => Build();

        static readonly string[] ClipNames = { "Idle", "Run", "Attack", "Hit", "Kneel", "Spared", "Death" };
        static readonly string[] LoopClips = { "Idle", "Run", "Kneel", "Spared" };

        /// <summary>
        /// Настройки анимаций прямо в импортере FBX (сохраняются в .meta): Humanoid, клипы по именам
        /// дублей ("Goblin_Evil|Idle" → "Idle"), петли, движение на месте. Переимпорт только при расхождении.
        /// </summary>
        public static void EnsureImportSettings()
        {
            var mi = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (mi == null) return;
            bool dirty = false;
            if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
            if (!mi.importAnimation) { mi.importAnimation = true; dirty = true; }
            if (dirty) mi.SaveAndReimport();

            var current = mi.clipAnimations.Select(c => c.name).OrderBy(n => n);
            if (current.SequenceEqual(ClipNames.OrderBy(n => n))) return;

            var clips = mi.defaultClipAnimations
                .Where(c => ClipNames.Contains(Short(c.takeName)))
                .GroupBy(c => Short(c.takeName)).Select(g => g.First()).ToArray();
            foreach (var c in clips)
            {
                c.name = Short(c.takeName);
                c.loopTime = LoopClips.Contains(c.name);
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            if (clips.Length == 0)
            {
                Debug.LogWarning("[Goblin] В FBX нет дублей анимаций: " + string.Join(", ", mi.defaultClipAnimations.Select(c => c.takeName)));
                return;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
        }

        static string Short(string take) => take.Substring(take.LastIndexOf('|') + 1);

        /// <summary>Контроллер или null, если клипов нет (тогда гоблин стоит в позе привязки, а не проваливается).</summary>
        public static AnimatorController Build()
        {
            EnsureImportSettings();
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            if (!clips.ContainsKey("Idle"))
            {
                Debug.LogWarning($"[Goblin] Нет клипов в {ModelPath}, аниматор не назначен");
                return null;
            }
            AnimationClip Clip(string n)
            {
                if (!clips.TryGetValue(n, out var c)) Debug.LogWarning($"[Goblin] Нет клипа {n} в {ModelPath}");
                return c;
            }

            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Kneeling", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Spared", AnimatorControllerParameterType.Bool);

            var sm = ctrl.layers[0].stateMachine;

            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Run"), RunSpeed);
            sm.defaultState = loco;

            var attack = sm.AddState("Attack"); attack.motion = Clip("Attack");
            var hit = sm.AddState("Hit"); hit.motion = Clip("Hit");
            var kneel = sm.AddState("Kneel"); kneel.motion = Clip("Kneel");
            var spared = sm.AddState("Spared"); spared.motion = Clip("Spared");
            var death = sm.AddState("Death"); death.motion = Clip("Death");

            // Любое состояние → смерть / пощада / колени (в этом порядке приоритета)
            AnyTo(sm, death, 0.15f, ("Dead", AnimatorConditionMode.If));
            AnyTo(sm, spared, 0.5f, ("Spared", AnimatorConditionMode.If), ("Dead", AnimatorConditionMode.IfNot));
            AnyTo(sm, kneel, 0.4f, ("Kneeling", AnimatorConditionMode.If), ("Dead", AnimatorConditionMode.IfNot), ("Spared", AnimatorConditionMode.IfNot));

            To(loco, attack, 0.1f, null, ("Attack", AnimatorConditionMode.If));
            To(attack, loco, 0.15f, 0.85f);
            To(loco, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If));
            To(attack, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If));
            To(hit, loco, 0.15f, 0.8f);

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        public static Avatar LoadAvatar() =>
            AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();

        static void AnyTo(AnimatorStateMachine sm, AnimatorState dst, float dur, params (string p, AnimatorConditionMode m)[] conds)
        {
            var t = sm.AddAnyStateTransition(dst);
            t.canTransitionToSelf = false;
            t.duration = dur;
            t.hasExitTime = false;
            foreach (var c in conds) t.AddCondition(c.m, 0f, c.p);
        }

        static void To(AnimatorState src, AnimatorState dst, float dur, float? exitTime, params (string p, AnimatorConditionMode m)[] conds)
        {
            var t = src.AddTransition(dst);
            t.duration = dur;
            t.hasExitTime = exitTime.HasValue;
            if (exitTime.HasValue) t.exitTime = exitTime.Value;
            foreach (var c in conds) t.AddCondition(c.m, 0f, c.p);
        }
    }
}
