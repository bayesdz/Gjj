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
    /// Модель (Goblin_Mixamo.fbx) зариггена авторигером Mixamo на самой сетке гоблина,
    /// клипы (Goblin/Mixamo/Goblin_*.fbx) скачаны на том же скелете. Челюсть перепривязана к голове
    /// в Art/Goblin/Goblin_Mixamo.blend. Второй слой сжимает пальцы в кулак вокруг кинжалов.
    /// Пересоздаётся при каждом вызове, чтобы контроллер всегда совпадал с кодом.
    /// </summary>
    public static class GoblinAnimator
    {
        public const string ModelPath = "Assets/_Game/Art/Characters/Goblin/Goblin_Mixamo.fbx";
        const string MixamoFolder = "Assets/_Game/Art/Characters/Goblin/Mixamo/";
        const string Dir = "Assets/_Game/Art/Characters/Goblin/";
        const string ControllerPath = Dir + "Goblin.controller";
        const string FistClipPath = Dir + "Goblin_Fist.anim";
        const string FistMaskPath = Dir + "Goblin_Fingers.mask";
        const float RunSpeed = 2.8f; // EnemyController.moveSpeed

        [MenuItem("False Paradise/Rebuild Goblin Animator")]
        static void Menu() => Build();

        static readonly string[] Clips = { "Idle", "Run", "Attack1", "Attack2", "Hit", "Kneel", "Spared", "Death" };
        static readonly string[] LoopClips = { "Idle", "Run", "Kneel" }; // Spared = подъём с колен, держит последний кадр

        static string ClipPath(string clip) => MixamoFolder + "Goblin_" + clip + ".fbx";

        /// <summary>
        /// Если FBX заменили (тот же путь, другой файл), в .meta остаётся описание аватара от старого скелета:
        /// при замене клипов Y Bot → гоблин тело уходило по колено в пол, голова гнулась в грудь.
        /// Храним хэш файла в userData; при расхождении сбрасываем аватар и клипы — Unity строит их заново.
        /// </summary>
        static void ResetIfFileChanged(ModelImporter mi, string path)
        {
            string hash = Hash128.Compute(System.IO.File.ReadAllBytes(path)).ToString();
            if (mi.userData == hash) return;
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
        }

        static void EnsureModelImport()
        {
            var mi = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (mi == null) return;
            ResetIfFileChanged(mi, ModelPath);
            bool dirty = false;
            if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
            if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
            if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (dirty) mi.SaveAndReimport();
        }

        /// <summary>Каждый клип: Humanoid, один клип с именем состояния, петля, корень на месте. Переимпорт только при расхождении.</summary>
        static void EnsureClipImport(string clip)
        {
            var mi = AssetImporter.GetAtPath(ClipPath(clip)) as ModelImporter;
            if (mi == null) return;
            ResetIfFileChanged(mi, ClipPath(clip));
            bool loop = LoopClips.Contains(clip);
            bool dirty = false;
            if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
            if (!mi.importAnimation) { mi.importAnimation = true; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (dirty) mi.SaveAndReimport();

            var cur = mi.clipAnimations;
            if (cur.Length == 1 && cur[0].name == clip && cur[0].loopTime == loop && cur[0].lockRootPositionXZ) return;

            var c = mi.defaultClipAnimations.FirstOrDefault();
            if (c == null) { Debug.LogWarning($"[Goblin] В {ClipPath(clip)} нет анимации"); return; }
            c.name = clip;
            c.loopTime = loop;
            c.lockRootRotation = true;
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true;
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
            mi.clipAnimations = new[] { c };
            mi.SaveAndReimport();
        }

        /// <summary>Контроллер или null, если клипов нет (тогда гоблин стоит в позе привязки).</summary>
        public static AnimatorController Build()
        {
            EnsureModelImport();
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var n in Clips)
            {
                EnsureClipImport(n);
                var c = AssetDatabase.LoadAllAssetsAtPath(ClipPath(n)).OfType<AnimationClip>()
                    .FirstOrDefault(a => !a.name.StartsWith("__preview__"));
                if (c != null) clips[n] = c;
                else Debug.LogWarning($"[Goblin] Нет клипа {ClipPath(n)}");
            }
            if (!clips.ContainsKey("Idle"))
            {
                Debug.LogWarning($"[Goblin] Нет клипов в {MixamoFolder}, аниматор не назначен");
                return null;
            }
            AnimationClip Clip(string n) => clips.TryGetValue(n, out var c) ? c : clips["Idle"];

            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Kneeling", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Spared", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("AttackVariant", AnimatorControllerParameterType.Float);

            // IK Pass на базовом слое — для LookAtPlayer (голова смотрит на героя)
            var baseLayers = ctrl.layers; baseLayers[0].iKPass = true; ctrl.layers = baseLayers;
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
            // Attack1 (Stabbing (2)): выпад правой на ~0.5–0.7 с. Attack2 (Stabbing (3)): левой на ~0.6 с. Обе ускорены в 1.4 раза.
            var attack1 = sm.AddState("Attack1"); attack1.motion = Clip("Attack1"); attack1.speed = 1.4f;
            var attack2 = sm.AddState("Attack2"); attack2.motion = Clip("Attack2"); attack2.speed = 1.4f;
            var hit = sm.AddState("Hit"); hit.motion = Clip("Hit"); hit.speed = 1.2f;
            var kneel = sm.AddState("Kneel"); kneel.motion = Clip("Kneel");
            var spared = sm.AddState("Spared"); spared.motion = Clip("Spared");
            var death = sm.AddState("Death"); death.motion = Clip("Death");

            // Любое состояние → смерть / пощада / колени (в этом порядке приоритета)
            AnyTo(sm, death, 0.15f, ("Dead", AnimatorConditionMode.If, 0f));
            AnyTo(sm, spared, 0.5f, ("Spared", AnimatorConditionMode.If, 0f), ("Dead", AnimatorConditionMode.IfNot, 0f));
            AnyTo(sm, kneel, 0.4f, ("Kneeling", AnimatorConditionMode.If, 0f), ("Dead", AnimatorConditionMode.IfNot, 0f), ("Spared", AnimatorConditionMode.IfNot, 0f));

            To(loco, attack1, 0.1f, null, ("Attack", AnimatorConditionMode.If, 0f), ("AttackVariant", AnimatorConditionMode.Less, 0.5f));
            To(loco, attack2, 0.1f, null, ("Attack", AnimatorConditionMode.If, 0f), ("AttackVariant", AnimatorConditionMode.Greater, 0.5f));
            To(attack1, loco, 0.2f, 0.55f);
            To(attack2, loco, 0.2f, 0.75f);
            To(loco, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If, 0f));
            To(attack1, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If, 0f));
            To(attack2, hit, 0.05f, null, ("Hit", AnimatorConditionMode.If, 0f));
            To(hit, loco, 0.2f, 0.5f);

            // Слой «Кулаки»: только пальцы, всегда сжаты вокруг рукоятей кинжалов
            ctrl.AddLayer("Fists");
            var layers = ctrl.layers;
            var fists = layers[1];
            fists.defaultWeight = 1f;
            fists.blendingMode = AnimatorLayerBlendingMode.Override;
            fists.avatarMask = FingerMask();
            var fistState = fists.stateMachine.AddState("Fist");
            fistState.motion = FistClip();
            fists.stateMachine.defaultState = fistState;
            ctrl.layers = layers;

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        static AvatarMask FingerMask()
        {
            AssetDatabase.DeleteAsset(FistMaskPath);
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            AssetDatabase.CreateAsset(mask, FistMaskPath);
            return mask;
        }

        /// <summary>Поза кулака мышцами Humanoid: все фаланги согнуты, большой палец прижат.</summary>
        static AnimationClip FistClip()
        {
            AssetDatabase.DeleteAsset(FistClipPath);
            var clip = new AnimationClip { name = "Goblin_Fist" };
            foreach (var side in new[] { "Left", "Right" })
                foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    bool thumb = finger == "Thumb";
                    for (int j = 1; j <= 3; j++)
                        Set(clip, $"{side}Hand.{finger}.{j} Stretched", thumb ? -0.4f : -1f);
                    Set(clip, $"{side}Hand.{finger}.Spread", thumb ? 0.3f : 0f);
                }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, FistClipPath);
            return clip;
        }

        static void Set(AnimationClip clip, string muscle, float v) =>
            clip.SetCurve("", typeof(Animator), muscle, AnimationCurve.Constant(0f, 1f, v));

        public static Avatar LoadAvatar() =>
            AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();

        static void AnyTo(AnimatorStateMachine sm, AnimatorState dst, float dur, params (string p, AnimatorConditionMode m, float v)[] conds)
        {
            var t = sm.AddAnyStateTransition(dst);
            t.canTransitionToSelf = false;
            t.duration = dur;
            t.hasExitTime = false;
            foreach (var c in conds) t.AddCondition(c.m, c.v, c.p);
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
