using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FalseParadise.EditorTools
{
    /// <summary>
    /// Animator Controller злого гоблина под параметры EnemyController:
    /// float Speed, trigger Attack, trigger Hit, bool Kneeling, bool Dead, bool Spared.
    /// Клипы берутся из Mixamo (Goblin/Mixamo/Goblin_*.fbx) и через Humanoid переносятся на модель;
    /// если файла нет, используется клип из Goblin_Evil.fbx.
    /// Пересоздаётся при каждом вызове, чтобы контроллер всегда совпадал с кодом.
    /// </summary>
    public static class GoblinAnimator
    {
        public const string ModelPath = "Assets/_Game/Art/Characters/Goblin/Goblin_Evil.fbx";
        const string MixamoFolder = "Assets/_Game/Art/Characters/Goblin/Mixamo/";
        const string ControllerPath = "Assets/_Game/Art/Characters/Goblin/Goblin.controller";
        const float RunSpeed = 2.8f; // EnemyController.moveSpeed

        [MenuItem("False Paradise/Rebuild Goblin Animator")]
        static void Menu() => Build();

        static readonly string[] ClipNames = { "Idle", "Run", "Attack", "Hit", "Kneel", "Spared", "Death" };
        static readonly string[] MixamoClips = { "Idle", "Run", "Attack1", "Attack2", "Hit", "Kneel", "Spared", "Death" };
        static readonly string[] LoopClips = { "Idle", "Run", "Kneel", "Spared" };
        static readonly string[] MixamoLoopClips = { "Idle", "Run", "Kneel" }; // Spared = подъём с колен, держит последний кадр

        static string MixamoPath(string clip) => MixamoFolder + "Goblin_" + clip + ".fbx";

        /// <summary>
        /// Настройки анимаций прямо в импортере FBX (сохраняются в .meta): Humanoid, клипы по именам
        /// дублей ("Goblin_Evil|Idle" → "Idle"), петли, движение на месте. Переимпорт только при расхождении.
        /// </summary>
        /// <summary>
        /// Если FBX заменили (тот же путь, другой файл), в .meta остаётся аватар от прежнего скелета —
        /// тогда гоблин проваливается в пол и гнётся. Храним хэш файла в userData; при расхождении
        /// сбрасываем аватар и клипы, Unity строит их заново. Возвращает true, если был сброс.
        /// </summary>
        static bool ResetIfFileChanged(ModelImporter mi, string path)
        {
            string hash = Hash128.Compute(System.IO.File.ReadAllBytes(path)).ToString();
            if (mi.userData == hash) return false;
            var hd = mi.humanDescription;
            hd.human = new HumanBone[0];
            hd.skeleton = new SkeletonBone[0];
            mi.humanDescription = hd;
            mi.autoGenerateAvatarMappingIfUnspecified = true;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.clipAnimations = new ModelImporterClipAnimation[0];
            mi.userData = hash;
            mi.SaveAndReimport();
            Debug.Log($"[Goblin] {path}: файл изменился, аватар и клипы пересозданы");
            return true;
        }

        public static void EnsureImportSettings()
        {
            var mi = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (mi == null) return;
            if (ResetIfFileChanged(mi, ModelPath)) mi = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            bool dirty = false;
            if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
            if (!mi.importAnimation) { mi.importAnimation = true; dirty = true; }
            if (dirty) mi.SaveAndReimport();

            // Автоматическая разметка не находит кость Chest: без неё грудной отдел Mixamo-клипов
            // уходит в шею и голову (голова «смотрит в пол» и проходит сквозь тело).
            var hd = mi.humanDescription;
            if (hd.human != null && hd.human.Length > 0 && !hd.human.Any(h => h.humanName == "Chest"))
            {
                hd.human = hd.human.Append(new HumanBone
                {
                    humanName = "Chest", boneName = "Chest", limit = new HumanLimit { useDefaultValues = true }
                }).ToArray();
                mi.humanDescription = hd;
                mi.SaveAndReimport();
            }
            ApplyMuscleLimits(mi);

            var current = mi.clipAnimations.Select(c => c.name).OrderBy(n => n);
            if (current.SequenceEqual(ClipNames.OrderBy(n => n))) return;

            var clips = mi.defaultClipAnimations
                .Where(c => ClipNames.Contains(Short(c.takeName)))
                .GroupBy(c => Short(c.takeName)).Select(g => g.First()).ToArray();
            foreach (var c in clips) InPlace(c, Short(c.takeName), LoopClips.Contains(Short(c.takeName)));
            if (clips.Length == 0)
            {
                Debug.LogWarning("[Goblin] В FBX нет дублей анимаций: " + string.Join(", ", mi.defaultClipAnimations.Select(c => c.takeName)));
                return;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
        }

        // Доля стандартного диапазона мышц Humanoid. Клипы Mixamo (особенно Stabbing и Hit) сильно
        // крутят и опускают голову (Head Turn до 2.0, Neck Nod −0.8–1.0) и поднимают плечи: у гоблина
        // с вынесенной вперёд головой она уходит в тело. Узкий диапазон смягчает эти движения.
        static readonly (string bone, float scale)[] MuscleScale =
        {
            ("Neck", 0.3f), ("Head", 0.3f),
            ("LeftShoulder", 0.5f), ("RightShoulder", 0.5f),
            ("Chest", 0.75f),
        };

        static void ApplyMuscleLimits(ModelImporter mi)
        {
            var hd = mi.humanDescription;
            if (hd.human == null || hd.human.Length == 0) return;
            var human = hd.human;
            bool changed = false;
            for (int i = 0; i < human.Length; i++)
            {
                int k = System.Array.FindIndex(MuscleScale, m => m.bone == human[i].humanName);
                if (k < 0) continue;
                int bi = System.Array.IndexOf(HumanTrait.BoneName, human[i].humanName);
                if (bi < 0) continue;
                float s = MuscleScale[k].scale;
                Vector3 min = Vector3.zero, max = Vector3.zero;
                for (int d = 0; d < 3; d++)
                {
                    int m = HumanTrait.MuscleFromBone(bi, d);
                    if (m < 0) continue;
                    min[d] = HumanTrait.GetMuscleDefaultMin(m) * s;
                    max[d] = HumanTrait.GetMuscleDefaultMax(m) * s;
                }
                var lim = human[i].limit;
                if (!lim.useDefaultValues && (lim.min - min).sqrMagnitude < 0.01f && (lim.max - max).sqrMagnitude < 0.01f) continue;
                float axisLen = lim.axisLength;
                if (axisLen <= 0f)
                {
                    // Длина кости = расстояние до ребёнка в опорной позе
                    var boneName = human[i].boneName;
                    int si = System.Array.FindIndex(hd.skeleton, b => b.name == boneName);
                    for (int j = si + 1; si >= 0 && j < hd.skeleton.Length && axisLen <= 0f; j++)
                        axisLen = hd.skeleton[j].position.magnitude;
                    if (axisLen <= 0f) axisLen = 0.1f;
                }
                human[i].limit = new HumanLimit { useDefaultValues = false, min = min, max = max, center = Vector3.zero, axisLength = axisLen };
                changed = true;
            }
            if (!changed) return;
            hd.human = human;
            mi.humanDescription = hd;
            mi.SaveAndReimport();
        }

        /// <summary>Каждый Mixamo-файл: Humanoid, один клип с именем состояния, петля, корень на месте.</summary>
        static void EnsureMixamoImportSettings(string clip)
        {
            var mi = AssetImporter.GetAtPath(MixamoPath(clip)) as ModelImporter;
            if (mi == null) return;
            if (ResetIfFileChanged(mi, MixamoPath(clip))) mi = (ModelImporter)AssetImporter.GetAtPath(MixamoPath(clip));
            bool loop = MixamoLoopClips.Contains(clip);
            bool dirty = false;
            if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
            if (!mi.importAnimation) { mi.importAnimation = true; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (dirty) mi.SaveAndReimport();

            var cur = mi.clipAnimations;
            if (cur.Length == 1 && cur[0].name == clip && cur[0].loopTime == loop && cur[0].lockRootPositionXZ) return;

            var src = mi.defaultClipAnimations.FirstOrDefault();
            if (src == null) { Debug.LogWarning($"[Goblin] В {MixamoPath(clip)} нет анимации"); return; }
            InPlace(src, clip, loop);
            mi.clipAnimations = new[] { src };
            mi.SaveAndReimport();
        }

        static void InPlace(ModelImporterClipAnimation c, string name, bool loop)
        {
            c.name = name;
            c.loopTime = loop;
            c.lockRootRotation = true;
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true;
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
        }

        static string Short(string take) => take.Substring(take.LastIndexOf('|') + 1);

        /// <summary>Контроллер или null, если клипов нет (тогда гоблин стоит в позе привязки, а не проваливается).</summary>
        public static AnimatorController Build()
        {
            EnsureImportSettings();
            foreach (var c in MixamoClips) EnsureMixamoImportSettings(c);

            var embedded = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            var mixamo = new Dictionary<string, AnimationClip>();
            foreach (var n in MixamoClips)
            {
                var c = AssetDatabase.LoadAllAssetsAtPath(MixamoPath(n)).OfType<AnimationClip>()
                    .FirstOrDefault(a => !a.name.StartsWith("__preview__"));
                if (c != null) mixamo[n] = c;
            }

            AnimationClip Clip(string n, string fallback = null)
            {
                if (mixamo.TryGetValue(n, out var c)) return c;
                if (embedded.TryGetValue(fallback ?? n, out c)) return c;
                Debug.LogWarning($"[Goblin] Нет клипа {n}");
                return null;
            }
            if (Clip("Idle") == null)
            {
                Debug.LogWarning($"[Goblin] Нет клипов ни в {MixamoFolder}, ни в {ModelPath}, аниматор не назначен");
                return null;
            }

            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Kneeling", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Spared", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("AttackVariant", AnimatorControllerParameterType.Float);

            var sm = ctrl.layers[0].stateMachine;

            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Run"), RunSpeed);
            sm.defaultState = loco;
            // Каждый раз, возвращаясь в бег/ожидание, заново бросаем жребий, какой будет следующая атака
            loco.AddStateMachineBehaviour<RandomizeFloat>().parameter = "AttackVariant";

            // Удар должен приходиться на ~0.4 с после триггера (EnemyController.attackWindup).
            // Attack1 (Stabbing (1)): выпад правой на ~0.45 с. Attack2 (Stabbing): левой на ~0.6 с → ускорен в 1.4 раза.
            var attack1 = sm.AddState("Attack1"); attack1.motion = Clip("Attack1", "Attack");
            var attack2 = sm.AddState("Attack2"); attack2.motion = Clip("Attack2", "Attack");
            if (mixamo.ContainsKey("Attack2")) attack2.speed = 1.4f;
            var hit = sm.AddState("Hit"); hit.motion = Clip("Hit"); hit.speed = 1.2f;
            var kneel = sm.AddState("Kneel"); kneel.motion = Clip("Kneel");
            var spared = sm.AddState("Spared"); spared.motion = Clip("Spared");
            var death = sm.AddState("Death"); death.motion = Clip("Death");

            // Любое состояние → смерть / пощада / колени (в этом порядке приоритета)
            AnyTo(sm, death, 0.15f, ("Dead", AnimatorConditionMode.If));
            AnyTo(sm, spared, 0.5f, ("Spared", AnimatorConditionMode.If), ("Dead", AnimatorConditionMode.IfNot));
            AnyTo(sm, kneel, 0.4f, ("Kneeling", AnimatorConditionMode.If), ("Dead", AnimatorConditionMode.IfNot), ("Spared", AnimatorConditionMode.IfNot));

            bool mix = mixamo.ContainsKey("Attack1");
            To(loco, attack1, 0.1f, null, ("Attack", AnimatorConditionMode.If, 0f), ("AttackVariant", AnimatorConditionMode.Less, 0.5f));
            To(loco, attack2, 0.1f, null, ("Attack", AnimatorConditionMode.If, 0f), ("AttackVariant", AnimatorConditionMode.Greater, 0.5f));
            To(attack1, loco, 0.2f, mix ? 0.65f : 0.85f);
            To(attack2, loco, 0.2f, mix ? 0.72f : 0.85f);
            To(loco, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If, 0f));
            To(attack1, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If, 0f));
            To(attack2, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If, 0f));
            To(hit, loco, 0.2f, mixamo.ContainsKey("Hit") ? 0.5f : 0.8f);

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

        static void To(AnimatorState src, AnimatorState dst, float dur, float? exitTime, params (string p, AnimatorConditionMode m, float v)[] conds)
        {
            var t = src.AddTransition(dst);
            t.duration = dur;
            t.hasExitTime = exitTime.HasValue;
            if (exitTime.HasValue) t.exitTime = exitTime.Value;
            foreach (var c in conds) t.AddCondition(c.m, c.v, c.p);
        }
    }
}
