#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OttMoonrise.Movement;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OttMoonrise.Combat.Tests
{
    public sealed class CombatPlayModeTests
    {
        private static readonly WaitForFixedUpdate FixedStep = new WaitForFixedUpdate();
        private Keyboard keyboard;
        private Mouse mouse;
        private Touchscreen touchscreen;
        private InputSettings settings;
        private InputSettings.EditorInputBehaviorInPlayMode previousEditorBehavior;
        private InputSettings.BackgroundBehavior previousBackgroundBehavior;
        private PlayerCombat2D combat;
        private PlayerMotor2D motor;
        private DamageReceiver2D health;
        private Rigidbody2D body;
        private TrainingEnemy2D[] enemies;
        private readonly List<(CombatCommand command, int step)> attacks = new List<(CombatCommand, int)>();

        [UnitySetUp]
        public IEnumerator OpenArena()
        {
            settings = InputSystem.settings;
            previousEditorBehavior = settings.editorInputBehaviorInPlayMode;
            previousBackgroundBehavior = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/CombatTest.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            combat = UnityEngine.Object.FindFirstObjectByType<PlayerCombat2D>();
            Assert.That(combat, Is.Not.Null);
            motor = combat.GetComponent<PlayerMotor2D>();
            health = combat.GetComponent<DamageReceiver2D>();
            body = combat.GetComponent<Rigidbody2D>();
            enemies = UnityEngine.Object.FindObjectsByType<TrainingEnemy2D>(FindObjectsSortMode.None)
                .OrderBy(enemy => enemy.name).ToArray();
            Assert.That(enemies.Length, Is.EqualTo(2));
            attacks.Clear();
            combat.AttackStarted += RecordAttack;
            yield return Until(() => motor.IsGrounded, "The assassin did not settle in the arena.");
        }

        [TearDown]
        public void RestoreInput()
        {
            if (combat != null)
                combat.AttackStarted -= RecordAttack;
            foreach (var device in new InputDevice[] { keyboard, mouse, touchscreen })
                if (device != null && device.added)
                    InputSystem.RemoveDevice(device);
            if (settings != null)
            {
                settings.editorInputBehaviorInPlayMode = previousEditorBehavior;
                settings.backgroundBehavior = previousBackgroundBehavior;
            }
        }

        [UnityTest]
        public IEnumerator OneMousePressIsOneStrikeAndExpiredComboStartsOver()
        {
            Click(true);
            yield return Until(() => attacks.Count == 1, "The mouse did not start an attack.");
            yield return Steps(48);
            Assert.That(attacks, Is.EqualTo(new[] { (CombatCommand.Basic, 1) }));

            Click(false);
            Click(true);
            yield return Until(() => attacks.Count == 2, "A fresh click did not fire.");
            Assert.That(attacks[1], Is.EqualTo((CombatCommand.Basic, 1)));
        }

        [UnityTest]
        public IEnumerator FourBufferedClicksHitOnceEachForTheirConfiguredDamage()
        {
            var target = Dummy(0, 1.05f);
            var behind = Dummy(1, -1.05f);
            int remaining = target.Health;
            Click(true);
            for (int step = 1; step <= 4; step++)
            {
                int expected = step;
                yield return Until(() => attacks.Count == expected, $"Basic {step} did not start.");
                Click(false);
                Assert.That(attacks[step - 1], Is.EqualTo((CombatCommand.Basic, step)));
                var attack = combat.Profile.basicCombo[step - 1];
                remaining = Mathf.Max(0, remaining - attack.damage);
                yield return Until(() => combat.Elapsed >= attack.Duration - .12f, "The attack did not advance.");
                Assert.That(target.Health, Is.EqualTo(remaining), $"Basic {step} applied incorrect or repeated damage.");
                if (step < 4)
                    Click(true);
            }
            yield return Until(() => combat.CurrentAttack == null, "The finisher did not recover.");
            Assert.That(target.Health, Is.Zero);
            Assert.That(behind.Health, Is.EqualTo(behind.MaxHealth));
            Assert.That(attacks.Count, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator BasicAttackWorksDuringAnAirborneJump()
        {
            Keys(Key.Space);
            yield return Until(() => body.linearVelocity.y > 5f, "Jump did not leave the ground.");
            yield return StartBasic(1);
            Assert.That(motor.IsGrounded, Is.False);
            Assert.That(body.linearVelocity.y, Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator ShadowSlashAdvancesDealsDamageAndUsesOnlyItsOwnCooldown()
        {
            var target = Dummy(0, 2.35f);
            float x = body.position.x;
            Keys(Key.Q);
            yield return Until(() => combat.CurrentCommand == CombatCommand.ShadowSlash, "Q did not start.");
            Assert.That(combat.CooldownRemaining(CombatCommand.ShadowSlash), Is.EqualTo(4f).Within(.06f));
            Keys();
            yield return Until(() => target.Health < target.MaxHealth, "The lunge missed its target.");
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - combat.Profile.shadowSlash.damage));
            Assert.That(motor.IsDashInvulnerable, Is.False);
            Assert.That(motor.DashCharges, Is.EqualTo(2));
            yield return Until(() => combat.CurrentAttack == null, "Q did not recover.");
            Assert.That(body.position.x - x, Is.GreaterThan(1.8f));
            Keys(Key.Q);
            yield return Steps(3);
            Assert.That(combat.CurrentAttack, Is.Null);
            Assert.That(attacks.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ScytheDanceHitsBothSidesAtControlledIntervals()
        {
            var left = Dummy(0, -1.35f);
            var right = Dummy(1, 1.35f);
            Keys(Key.E);
            yield return Until(() => combat.CurrentCommand == CombatCommand.ScytheDance, "E did not start.");
            Keys();
            Assert.That(combat.CooldownRemaining(CombatCommand.ScytheDance), Is.EqualTo(6f).Within(.06f));
            yield return Until(() => left.Health < left.MaxHealth && right.Health < right.MaxHealth, "E missed a side.");
            int damage = combat.Profile.scytheDance.damage;
            yield return Steps(5);
            Assert.That(left.Health, Is.EqualTo(left.MaxHealth - damage));
            Assert.That(right.Health, Is.EqualTo(right.MaxHealth - damage));
            yield return Until(() => combat.CurrentAttack == null, "E did not recover.");
            Assert.That(left.Health, Is.EqualTo(left.MaxHealth - 3 * damage));
            Assert.That(right.Health, Is.EqualTo(right.MaxHealth - 3 * damage));
            Keys(Key.E);
            yield return Steps(3);
            Assert.That(attacks.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator FatalEclipseDoesDamageOnlyAfterItsWindup()
        {
            var target = Dummy(0, 1.25f);
            Keys(Key.R);
            yield return Until(() => combat.CurrentCommand == CombatCommand.FatalEclipse, "R did not start.");
            Assert.That(combat.CooldownRemaining(CombatCommand.FatalEclipse), Is.EqualTo(10f).Within(.06f));
            Keys();
            yield return Steps(14);
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth));
            yield return Until(() => target.Health < target.MaxHealth, "R never resolved its hit.");
            Assert.That(combat.Elapsed, Is.GreaterThanOrEqualTo(combat.Profile.fatalEclipse.windup));
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - combat.Profile.fatalEclipse.damage));
            yield return Until(() => combat.CurrentAttack == null, "R did not recover.");
            Keys(Key.R);
            yield return Steps(3);
            Assert.That(attacks.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator BasicOneTwoShadowSlashThenBasicThree()
        {
            yield return StartBasic(1);
            yield return Until(() => combat.Elapsed >= .23f, "The first chain window did not start.");
            yield return StartBasic(2);
            yield return Until(() => combat.CurrentAttack.CanCancel(combat.Elapsed), "Basic 2 did not enter its cancel window.");
            Keys(Key.Q);
            yield return Until(() => combat.CurrentCommand == CombatCommand.ShadowSlash, "Q did not cancel Basic 2.");
            Keys();
            yield return Until(() => combat.CurrentAttack == null, "Q did not finish.");
            yield return StartBasic(3);
            Assert.That(attacks.Select(attack => attack.command), Is.EqualTo(new[]
                { CombatCommand.Basic, CombatCommand.Basic, CombatCommand.ShadowSlash, CombatCommand.Basic }));
        }

        [UnityTest]
        public IEnumerator BasicDanceDashBasicRespectsTheCancelWindow()
        {
            yield return StartBasic(1);
            Keys(Key.E);
            yield return Steps(2);
            Assert.That(combat.CurrentCommand, Is.EqualTo(CombatCommand.Basic));
            yield return Until(() => combat.CurrentCommand == CombatCommand.ScytheDance, "The buffered E did not cancel in the window.");
            Keys(Key.J);
            yield return Steps(2);
            Assert.That(motor.IsDashing, Is.False);
            Assert.That(motor.DashCharges, Is.EqualTo(2));
            Keys();
            yield return Until(() => combat.CurrentAttack.CanCancel(combat.Elapsed), "E did not enter its dash cancel window.");
            Keys(Key.J);
            yield return Until(() => motor.IsDashing, "Dash did not cancel E.");
            Assert.That(combat.CurrentAttack, Is.Null);
            Assert.That(motor.DashCharges, Is.EqualTo(1));
            Keys();
            yield return StartBasic(2);
        }

        [UnityTest]
        public IEnumerator EnemyPursuesTelegraphsAndDamagesAnExposedPlayer()
        {
            float initialX = enemies[0].transform.position.x;
            Position(body, new Vector2(-7f, .60f));
            yield return Until(() => enemies[0].Phase == EnemyPhase.Pursuing, "The enemy did not detect the player.");
            yield return Until(() => enemies[0].Phase == EnemyPhase.Windup, "The enemy never reached attack range.", 100);
            Assert.That(enemies[0].transform.position.x, Is.LessThan(initialX - 1f));
            Assert.That(enemies[0].transform.Find("Attack Telegraph").GetComponent<SpriteRenderer>().enabled, Is.True);
            int hp = health.Health;
            yield return Steps(8);
            Assert.That(health.Health, Is.EqualTo(hp));
            yield return Until(() => health.Health < hp, "The enemy strike never hit.");
            Assert.That(health.Health, Is.EqualTo(hp - 2));
            Assert.That(health.IsStaggered, Is.True);
            Assert.That(body.linearVelocity.x, Is.LessThan(-2f));
        }

        [UnityTest]
        public IEnumerator DashEvadesTheActualEnemyStrike()
        {
            Position(enemies[0].GetComponent<Rigidbody2D>(), body.position + new Vector2(1.35f, 0f));
            DamageResult result = DamageResult.Ignored;
            health.DamageResolved += value => result = value;
            yield return Until(() => enemies[0].Phase == EnemyPhase.Windup, "The enemy did not wind up.");
            double start = Time.fixedTimeAsDouble;
            yield return Until(() => Time.fixedTimeAsDouble - start >= .44d, "The windup did not advance.");
            Keys(Key.J);
            yield return Until(() => result == DamageResult.Evaded, "The dash did not evade the actual enemy hit.", 8);
            Assert.That(health.Health, Is.EqualTo(health.MaxHealth));
            Assert.That(motor.DashCharges, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator EnemyDiesOnceAndIsSafelyRemoved()
        {
            var enemy = enemies[0];
            var target = enemy.GetComponent<DamageReceiver2D>();
            Position(enemy.GetComponent<Rigidbody2D>(), body.position + new Vector2(1.6f, 0f));
            target.ApplyDamage(8);
            int deaths = 0;
            target.Died += () => deaths++;
            Keys(Key.R);
            yield return Until(() => deaths == 1, "A lethal strike did not resolve.");
            Assert.That(target.ApplyDamage(1), Is.EqualTo(DamageResult.Ignored));
            yield return Until(() => enemy == null, "The defeated enemy was not removed.");
            Assert.That(deaths, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CombatHudUpdatesHealthChargesAndCooldown()
        {
            var hud = UnityEngine.Object.FindFirstObjectByType<CombatHud2D>().transform;
            var skill = hud.Find("HUD Safe Area/Combat Panel/Skill Q").GetComponent<UnityEngine.UI.Text>();
            var enemy = hud.Find("HUD Safe Area/Combat Panel/Enemy 1").GetComponent<UnityEngine.UI.Text>();
            var player = hud.Find("HUD Safe Area/Panel/Health").GetComponent<UnityEngine.UI.Text>();
            var charge = hud.Find("HUD Safe Area/Panel/ChargeCount").GetComponent<UnityEngine.UI.Text>();
            Assert.That(skill.text, Does.Contain("Pronto"));
            health.ApplyDamage(2);
            enemies[0].GetComponent<DamageReceiver2D>().ApplyDamage(4);
            Keys(Key.Q);
            yield return Until(() => skill.text.Contains(" s") && !skill.text.Contains("Pronto"), "Q cooldown was not shown.");
            Assert.That(player.text, Does.Contain("10 / 12"));
            Assert.That(enemy.text, Does.Contain("38 / 42"));
            yield return Until(() => combat.CurrentAttack == null, "Q did not recover.");
            Keys(Key.J);
            yield return Until(() => charge.text == "1 / 2", "The HUD did not show the spent dash charge.");
        }

        [UnityTest]
        public IEnumerator SimulatedMultitouchMovesAndAttacksThroughTheSameActions()
        {
            var touch = UnityEngine.Object.FindFirstObjectByType<TouchControls2D>();
            var stick = touch.GetComponentInChildren<OnScreenStick>();
            var buttons = touch.GetComponentsInChildren<OnScreenButton>();
            Assert.That(buttons.Length, Is.EqualTo(6));
            var strike = buttons.Single(button => button.controlPath == "<Gamepad>/buttonWest");
            var skill = buttons.Single(button => button.controlPath == "<Gamepad>/buttonNorth");
            touchscreen = InputSystem.AddDevice<Touchscreen>();
            Canvas.ForceUpdateCanvases();
            Vector2 center = Center(stick);
            Vector2 right = center + Vector2.right * stick.movementRange * stick.GetComponentInParent<Canvas>().scaleFactor;
            Touch(1, TouchPhase.Began, center);
            yield return null;
            yield return null;
            Touch(1, TouchPhase.Moved, right);
            Touch(2, TouchPhase.Began, Center(strike));
            yield return Until(() => attacks.Count == 1 && body.linearVelocity.x > .1f, "Two touches did not move and attack together.");
            Assert.That(attacks[0], Is.EqualTo((CombatCommand.Basic, 1)));
            Touch(2, TouchPhase.Ended, Center(strike));
            yield return Until(() => combat.CurrentAttack == null, "The touch attack did not recover.");
            Touch(3, TouchPhase.Began, Center(skill));
            yield return Until(() => attacks.Count == 2, "The touch skill did not start.");
            Assert.That(attacks[1].command, Is.EqualTo(CombatCommand.ShadowSlash));
            var label = skill.transform.Find("Label").GetComponent<UnityEngine.UI.Text>();
            yield return Until(() => label.text.Contains(" s"), "The touch skill did not show its cooldown.");
            Touch(1, TouchPhase.Ended, right);
            Touch(3, TouchPhase.Ended, Center(skill));
        }

        private DamageReceiver2D Dummy(int index, float offset)
        {
            var enemy = enemies[index];
            enemy.enabled = false;
            var rigidbody = enemy.GetComponent<Rigidbody2D>();
            Position(rigidbody, body.position + new Vector2(offset, 0f));
            rigidbody.constraints |= RigidbodyConstraints2D.FreezePositionX;
            return enemy.GetComponent<DamageReceiver2D>();
        }

        [UnityTest]
        public IEnumerator FourBasicAttacksRenderDistinctMirroredArcsWithoutATarget()
        {
            var view = combat.GetComponentInChildren<ScythePreview2D>();
            Assert.That(view.isActiveAndEnabled, Is.True);
            var effect = view.transform.Find("Swing Effect").GetComponent<SpriteRenderer>();
            Keys(Key.A);
            yield return Until(() => motor.FacingDirection == -1, "The player did not turn left.");
            Keys();
            float firstWidth = 0f;
            var colors = new HashSet<Color>();
            for (int step = 1; step <= 4; step++)
            {
                yield return StartBasic(step);
                yield return Until(() => effect.enabled && effect.color.a > .90f, $"Basic {step} did not show an active arc.");
                Assert.That(effect.sprite.name, Is.EqualTo("SlashArc"));
                Assert.That(effect.sharedMaterial, Is.Not.Null);
                Assert.That(effect.sortingOrder, Is.GreaterThan(6));
                Assert.That(effect.transform.position.x, Is.LessThan(body.position.x));
                Assert.That(view.transform.localScale.x, Is.EqualTo(-1f));
                Assert.That(effect.flipY, Is.EqualTo(step == 2 || step == 4));
                colors.Add(new Color(effect.color.r, effect.color.g, effect.color.b));
                if (step == 1)
                    firstWidth = effect.transform.localScale.x;
                if (step == 3)
                    Assert.That(effect.transform.localEulerAngles.z, Is.InRange(45f, 85f));
                if (step == 4)
                    Assert.That(effect.transform.localScale.x, Is.GreaterThan(firstWidth * 1.3f));
                yield return Until(() => combat.CurrentAttack == null, "The strike did not recover.");
            }

            Assert.That(colors.Count, Is.EqualTo(4));
            yield return Until(() => !effect.enabled, "The arc remained visible after the attack.");
        }

        [UnityTest]
        public IEnumerator SkillEffectsUseTheirOwnArtForTheAttackDuration(
            [Values(CombatCommand.ShadowSlash, CombatCommand.ScytheDance, CombatCommand.FatalEclipse)] CombatCommand command)
        {
            var effect = combat.GetComponentInChildren<ScythePreview2D>()
                .transform.Find("Swing Effect").GetComponent<SpriteRenderer>();
            Key skill = command == CombatCommand.ShadowSlash ? Key.Q
                : command == CombatCommand.ScytheDance ? Key.E : Key.R;
            Keys(skill);
            yield return Until(() => combat.CurrentAttack != null && effect.enabled, "The skill did not present a start effect.");
            Assert.That(combat.CurrentCommand, Is.EqualTo(command));
            string expected = command == CombatCommand.ShadowSlash ? "ShadowTrail"
                : command == CombatCommand.ScytheDance ? "ScytheRing" : "EclipseSeal";
            Assert.That(effect.sprite.name, Is.EqualTo(expected));
            if (command == CombatCommand.FatalEclipse)
                yield return Until(() => effect.enabled && effect.sprite.name == "SlashArc",
                    "Eclipse never transitioned from its preparation seal to the strike.");
            Keys();
            yield return Until(() => combat.CurrentAttack == null && !effect.enabled,
                "The skill effect did not expire with the attack.");
        }

        [UnityTest]
        public IEnumerator ClickingAnOnScreenControlDoesNotAlsoTriggerMouseAttack()
        {
            var touch = UnityEngine.Object.FindFirstObjectByType<TouchControls2D>();
            var buttons = touch.GetComponentsInChildren<OnScreenButton>();
            var skill = buttons.Single(button => button.controlPath == "<Gamepad>/buttonNorth");
            var basic = buttons.Single(button => button.controlPath == "<Gamepad>/buttonWest");
            Canvas.ForceUpdateCanvases();

            Click(false, Center(skill));
            yield return null;
            Click(true, Center(skill));
            yield return Until(() => attacks.Count > 0, "The on-screen skill button did not respond to the mouse.");
            Assert.That(attacks[0].command, Is.EqualTo(CombatCommand.ShadowSlash));
            Click(false, Center(skill));
            yield return Until(() => combat.CurrentAttack == null, "The skill did not recover.");

            Click(false, Center(basic));
            yield return null;
            Click(true, Center(basic));
            yield return Until(() => attacks.Count == 2, "The on-screen attack button did not respond to the mouse.");
            Click(false, Center(basic));
            yield return Steps(26);
            Assert.That(attacks, Is.EqualTo(new[] { (CombatCommand.ShadowSlash, 0), (CombatCommand.Basic, 1) }));
        }

        [UnityTest]
        public IEnumerator HitFlashSparkAndHudAppearWhenDamageActuallyLands()
        {
            var target = Dummy(0, 1.07f);
            var armor = target.transform.Find("Visual/Armor").GetComponent<SpriteRenderer>();
            var marker = target.transform.Find("Hit Spark").GetComponent<SpriteRenderer>();
            var hud = UnityEngine.Object.FindFirstObjectByType<CombatHud2D>();
            var status = hud.transform.Find("HUD Safe Area/Combat Panel/Attack").GetComponent<UnityEngine.UI.Text>();
            Color original = armor.color;
            Assert.That(marker.enabled, Is.False);

            yield return StartBasic(1);
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth), "Damage began during preparation.");
            yield return Until(() => marker.enabled && status.text == "Acerto!", "The hit feedback did not become visible.");
            Assert.That(armor.color, Is.Not.EqualTo(original));
            Assert.That(marker.sprite.name, Is.EqualTo("HitSpark"));
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - 8));
            yield return Until(() => !marker.enabled && armor.color == original, "The flash did not expire.");
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - 8));
        }

        private static void Position(Rigidbody2D target, Vector2 position)
        {
            target.position = position;
            target.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private IEnumerator StartBasic(int expected)
        {
            int count = attacks.Count;
            Click(true);
            yield return Until(() => attacks.Count > count, "The next basic attack did not start.");
            Click(false);
            Assert.That(attacks[count], Is.EqualTo((CombatCommand.Basic, expected)));
        }

        private void RecordAttack(CombatCommand command, int step) => attacks.Add((command, step));

        private void Click(bool held, Vector2? position = null)
        {
            var state = new MouseState { position = position ?? new Vector2(Screen.width * .5f, Screen.height * .5f) };
            if (held)
                state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, state);
            InputSystem.Update();
        }

        private void Keys(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        private static Vector2 Center(Component control)
        {
            var rect = (RectTransform)control.transform;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        private void Touch(int id, TouchPhase phase, Vector2 position) =>
            InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = id, phase = phase, position = position });

        private static IEnumerator Steps(int count)
        {
            for (int index = 0; index < count; index++)
                yield return FixedStep;
        }

        private static IEnumerator Until(Func<bool> condition, string failure, int maxSteps = 75)
        {
            for (int index = 0; index < maxSteps && !condition(); index++)
                yield return FixedStep;
            Assert.That(condition(), Is.True, failure);
        }
    }
}
#endif
