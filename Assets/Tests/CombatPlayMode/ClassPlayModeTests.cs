#if UNITY_EDITOR
using System;
using System.Collections;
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
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OttMoonrise.Combat.Tests
{
    public sealed class ClassPlayModeTests
    {
        private const string SelectionPath = "Assets/Scenes/ClassSelection.unity";
        private static readonly WaitForFixedUpdate Tick = new WaitForFixedUpdate();
        private Keyboard keyboard;
        private Mouse mouse;
        private Touchscreen touch;
        private InputSettings settings;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;
        private InputSettings.BackgroundBehavior backgroundBehavior;
        private ClassArena2D arena;
        private PlayerCombat2D player;
        private PlayerMotor2D motor;
        private Rigidbody2D body;
        private RangedAttacks2D ranged;
        private TrainingEnemy2D[] enemies;

        [SetUp]
        public void SetUpInput()
        {
            settings = InputSystem.settings;
            editorBehavior = settings.editorInputBehaviorInPlayMode;
            backgroundBehavior = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void RestoreInput()
        {
            foreach (InputDevice device in new InputDevice[] { keyboard, mouse, touch })
                if (device != null && device.added)
                    InputSystem.RemoveDevice(device);
            settings.editorInputBehaviorInPlayMode = editorBehavior;
            settings.backgroundBehavior = backgroundBehavior;
        }

        [UnityTest]
        public IEnumerator OpensAllThreeClassesAndReturnsWithoutRestart()
        {
            yield return OpenSelection();
            string[] names = { "Assassino", "Arqueiro", "Mago" };
            foreach (string name in names)
            {
                yield return EnterArena(name);
                Assert.That(player.Profile, Is.SameAs(arena.CurrentClass.Profile));
                Assert.That(player.GetComponent<PlayerMotor2D>(), Is.Not.Null);
                Assert.That(motor.MaxDashCharges, Is.EqualTo(2));
                Assert.That(GameObject.Find("Classe atual").GetComponent<Text>().text, Is.EqualTo(name));
                FindButton("Trocar classe").onClick.Invoke();
                yield return Until(() => SceneManager.GetActiveScene().name == "ClassSelection", "Retorno ao menu falhou.");
                yield return null;
                Assert.That(ClassSelection2D.SelectedClass.displayName, Is.EqualTo(name));
            }
        }

        [UnityTest]
        public IEnumerator AssassinStillUsesScytheAndFourStepProfile()
        {
            yield return OpenArena("Assassino");
            var target = Dummy(0, 1.05f);
            MouseButton(true);
            yield return Until(() => player.ComboStep == 1, "O primeiro golpe da foice não iniciou.");
            MouseButton(false);
            yield return Until(() => target.Health == target.MaxHealth - 8, "O golpe original não atingiu o alvo.");
            Assert.That(player.Profile.basicCombo.Length, Is.EqualTo(4));
            Assert.That(player.GetComponentInChildren<ScythePreview2D>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator ArcherFiresOncePerClickAndRespectsConfiguredCadence()
        {
            yield return OpenArena("Arqueiro");
            var target = Dummy(0, 4f);
            MouseButton(true);
            Assert.That(ranged.ShotsFired, Is.Zero);
            MouseButton(false);
            yield return Until(() => ranged.ShotsFired == 1, "Primeira flecha ausente.");
            double first = Time.fixedTimeAsDouble;
            yield return Steps(2);
            MouseButton(true);
            MouseButton(false);
            yield return Until(() => ranged.ShotsFired == 2, "O segundo clique não disparou.");
            Assert.That(Time.fixedTimeAsDouble - first, Is.GreaterThanOrEqualTo(player.Profile.basicMinimumInterval - .001f));
            yield return Steps(24);
            Assert.That(ranged.ShotsFired, Is.EqualTo(2));
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - 12));
        }

        [UnityTest]
        public IEnumerator ArcherAirborneArrowFollowsFacingAndDashStillRecharges()
        {
            yield return OpenArena("Arqueiro");
            Keys(Key.A, Key.Space);
            yield return Until(() => !motor.IsGrounded && motor.FacingDirection == -1, "Pulo lateral não ocorreu.");
            Keys();
            MouseButton(true);
            MouseButton(false);
            yield return Until(() => ranged.ShotsFired == 1, "A flecha aérea não foi disparada.");
            Assert.That(player.AttackFacing, Is.EqualTo(-1));
            Assert.That(motor.IsGrounded, Is.False);
            yield return Until(() => player.CurrentAttack == null, "O disparo não recuperou.");
            Keys(Key.J);
            yield return Until(() => motor.IsDashing && motor.IsDashInvulnerable, "O dash defensivo não iniciou.");
            double first = Time.fixedTimeAsDouble;
            Keys();
            yield return Until(() => !motor.IsDashing, "O primeiro dash não terminou.");
            Keys(Key.J);
            yield return Until(() => motor.DashCharges == 0, "O segundo dash não gastou a carga.");
            Keys();
            yield return Until(() => motor.DashCharges == 2, "As duas cargas não voltaram juntas.", 130);
            Assert.That(Time.fixedTimeAsDouble - first, Is.EqualTo(2d).Within(.08d));
        }

        [UnityTest]
        public IEnumerator BasicProjectileStopsOnSolidScenery()
        {
            yield return OpenArena("Arqueiro");
            var target = Dummy(0, 4f);
            SolidAt(2f);
            MouseButton(true);
            MouseButton(false);
            yield return Until(() => ranged.ShotsFired == 1, "A flecha não saiu.");
            yield return Steps(32);
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth));
        }

        [UnityTest]
        public IEnumerator ArcherAimedArrowUsesItsOriginAngleAndSpeed([Values(0, 45, 90, 135, 180, 225, 270, 315)] int angle)
        {
            yield return OpenArena("Arqueiro");
            body.position = new Vector2(body.position.x, 5f);
            body.linearVelocity = Vector2.zero;
            body.constraints = RigidbodyConstraints2D.FreezeAll;
            Physics2D.SyncTransforms();
            Vector2 origin = player.BasicShotOrigin;
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * Vector3.right;
            Vector2 destination = origin + direction * 3.5f;
            var target = DummyAt(0, destination);
            MouseButton(true, destination);
            yield return Until(() => player.BasicAim.IsAiming, "Segurar não abriu a mira.");
            yield return Steps(20);
            Assert.That(ranged.ShotsFired, Is.Zero, "A mira disparou antes da soltura.");
            MouseButton(false, destination);
            yield return Until(() => ranged.ShotsFired == 1, "A flecha direcionada não saiu.");

            var projectile = FirstProjectile();
            Vector2 launch = projectile.position;
            Assert.That(Vector2.Distance(launch, origin), Is.LessThan(.03f));
            Assert.That(Vector2.Dot(projectile.Find("Forma").right, direction), Is.GreaterThan(.999f));
            yield return Tick;
            Vector2 delta = (Vector2)projectile.position - launch;
            float speed = player.Profile.basicCombo[0].projectile.speed;
            Assert.That(delta.magnitude / Time.fixedDeltaTime, Is.EqualTo(speed).Within(.05f));
            Assert.That(Vector2.Dot(delta.normalized, direction), Is.GreaterThan(.999f));
            yield return Until(() => target.Health == target.MaxHealth - 6, "A flecha não atingiu o alvo na direção selecionada.");
            yield return Steps(14);
            Assert.That(ranged.ShotsFired, Is.EqualTo(1));
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - 6));
        }

        [UnityTest]
        public IEnumerator BasicAimIndicatorFollowsCursorFromMuzzleAndHidesOnReleaseOrEscape()
        {
            yield return OpenArena("Mago");
            var indicator = player.transform.Find("Direção do ataque").GetComponent<LineRenderer>();
            Vector2 target = player.BasicShotOrigin + Vector2.up * 3f;
            MouseButton(true, target);
            yield return Until(() => indicator.enabled, "Faltou o indicador de mira.");
            MouseButton(true, target);
            yield return Until(() => Vector2.Dot(indicator.transform.right, Vector2.up) > .99f, "Indicador não aponta para cima.");
            Assert.That(Vector2.Distance(indicator.transform.position, player.BasicShotOrigin), Is.LessThan(.08f));

            target = player.BasicShotOrigin + new Vector2(-3f, -2f);
            MouseButton(true, target);
            yield return Until(() => Vector2.Dot(indicator.transform.right, new Vector2(-3f, -2f).normalized) > .99f,
                "O indicador não acompanhou a diagonal.");
            Keys(Key.Escape);
            yield return Until(() => !indicator.enabled, "Esc não ocultou a mira.");
            MouseButton(false, target);
            Keys();
            yield return Steps(4);
            Assert.That(ranged.ShotsFired, Is.Zero);

            MouseButton(true, target);
            yield return Until(() => indicator.enabled, "A segunda mira não apareceu.");
            MouseButton(false, target);
            yield return Until(() => !indicator.enabled && ranged.ShotsFired == 1, "Soltar precisa ocultar a mira e disparar.");
        }

        [UnityTest]
        public IEnumerator MageFiresDownThroughTheElevatedOneWayPlatform()
        {
            yield return OpenArena("Mago");
            var target = GameObject.Find("Alvo baixo 360").GetComponent<DamageReceiver2D>();
            var platform = GameObject.Find("Plataforma alta 360").GetComponent<BoxCollider2D>();
            Assert.That(platform.GetComponent<PlatformEffector2D>().useOneWay, Is.True);
            float footHeight = body.GetComponent<Collider2D>().bounds.extents.y;
            body.position = new Vector2(target.transform.position.x, platform.bounds.max.y + footHeight + .07f);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            yield return Steps(8);
            Assert.That(motor.IsGrounded, Is.True, "O jogador não pousou na plataforma elevada.");
            Assert.That(body.position.y, Is.GreaterThan(platform.bounds.max.y));
            MouseButton(true);
            yield return Until(() => player.BasicAim.IsAiming, "O tiro de cima não iniciou a mira.");
            MouseButton(false, target.transform.position);
            yield return Until(() => target.Health == target.MaxHealth - 8, "A plataforma One-Way bloqueou a centelha.");
            Assert.That(ranged.ShotsFired, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MageCanReleaseAimedShotWhileFalling()
        {
            yield return OpenArena("Mago");
            body.position = new Vector2(body.position.x, 5f);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            Vector2 target = player.BasicShotOrigin + new Vector2(2f, 2f);
            MouseButton(true, target);
            yield return Until(() => body.linearVelocity.y < -1f && player.BasicAim.IsAiming, "A mira não iniciou em queda.");
            MouseButton(false, target);
            yield return Until(() => ranged.ShotsFired == 1, "A centelha não disparou em queda.");
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
        }

        [UnityTest]
        public IEnumerator PiercingArrowDamagesTwoEnemiesOnceAndStartsCooldown()
        {
            yield return OpenArena("Arqueiro");
            var first = Dummy(0, 3.1f);
            var second = Dummy(1, 5.4f);
            yield return Cast(Key.Q, CombatCommand.ShadowSlash, 4f);
            yield return Until(() => second.Health < second.MaxHealth, "A flecha não atravessou o primeiro alvo.");
            Assert.That(first.Health, Is.EqualTo(first.MaxHealth - 15));
            Assert.That(second.Health, Is.EqualTo(second.MaxHealth - 15));
            yield return Until(() => player.CurrentAttack == null, "Q não recuperou.");
            Keys(Key.Q);
            yield return Steps(5);
            Keys();
            Assert.That(ranged.ShotsFired, Is.EqualTo(1));
            Assert.That(player.CurrentAttack, Is.Null);
        }

        [UnityTest]
        public IEnumerator ArrowRainMarksItsAreaAndHitsMultipleTimes()
        {
            yield return OpenArena("Arqueiro");
            var target = Dummy(0, -4.8f);
            var outside = Dummy(1, 3.5f);
            yield return CastAt(Key.E, CombatCommand.ScytheDance, 7f, target.transform.position);
            yield return Until(() => player.transform.Find("Área de efeito").GetComponent<SpriteRenderer>().enabled,
                "A área de chuva não apareceu.");
            yield return Until(() => target.Health < target.MaxHealth, "A chuva não atingiu a área selecionada.");
            int firstHit = target.Health;
            yield return Steps(10);
            Assert.That(target.Health, Is.EqualTo(firstHit), "O intervalo mínimo por alvo não foi respeitado.");
            yield return Until(() => player.CurrentAttack == null, "A chuva não terminou.", 90);
            Assert.That(target.Health, Is.LessThanOrEqualTo(target.MaxHealth - 15));
            Assert.That(outside.Health, Is.EqualTo(outside.MaxHealth));
        }

        [UnityTest]
        public IEnumerator LunarArrowPreparesAndExplodesOnScenery()
        {
            yield return OpenArena("Arqueiro");
            var first = Dummy(0, 3.8f);
            var second = Dummy(1, 4.2f);
            SolidAt(2.8f);
            yield return Cast(Key.R, CombatCommand.FatalEclipse, 10f);
            Assert.That(ranged.ShotsFired, Is.Zero);
            yield return Until(() => player.GetComponentsInChildren<SpriteRenderer>().Any(sprite => sprite.name == "Energia" && sprite.enabled),
                "A preparação lunar não apareceu.");
            yield return Until(() => second.Health < second.MaxHealth, "A explosão no cenário não atingiu os dois alvos.");
            Assert.That(first.Health, Is.EqualTo(first.MaxHealth - 32));
            Assert.That(second.Health, Is.EqualTo(second.MaxHealth - 32));
        }

        [UnityTest]
        public IEnumerator MageTapAndLongAimBothFireExactlyOneBasicProjectile()
        {
            yield return OpenArena("Mago");
            var target = Dummy(0, 4f);
            MouseButton(true);
            MouseButton(false);
            yield return Until(() => ranged.ShotsFired == 1, "Clique curto não disparou.");
            yield return Until(() => target.Health == target.MaxHealth - 8, "A centelha não aplicou dano.");
            yield return Until(() => player.CurrentAttack == null, "A centelha não recuperou.");
            MouseButton(true, target.transform.position);
            float x = body.position.x;
            Keys(Key.D);
            yield return Until(() => body.position.x > x + .6f && player.BasicAim.IsAiming, "A mira bloqueou a movimentação.");
            Keys();
            yield return Steps(34);
            Assert.That(player.BasicAim.IsAiming, Is.True);
            Assert.That(ranged.ShotsFired, Is.EqualTo(1));
            MouseButton(false, target.transform.position);
            yield return Until(() => ranged.ShotsFired == 2, "Soltar a mira não disparou.");
            Assert.That(player.CurrentAttack, Is.SameAs(player.Profile.basicCombo[0]));
            yield return Until(() => target.Health == target.MaxHealth - 16, "O ataque segurado precisa manter 8 de dano.");
            yield return Steps(22);
            Assert.That(ranged.ShotsFired, Is.EqualTo(2));
            Assert.That(player.BasicAim.IsAiming, Is.False);
        }

        [UnityTest]
        public IEnumerator MageCanAbandonBasicAimWithDefensiveDash()
        {
            yield return OpenArena("Mago");
            MouseButton(true);
            yield return Until(() => player.BasicAim.IsAiming, "A mira básica não começou.");
            Keys(Key.J);
            yield return Until(() => motor.IsDashing, "Mira bloqueou a esquiva.");
            Assert.That(player.BasicAim.IsAiming, Is.False);
            MouseButton(false);
            Keys();
            yield return Until(() => !motor.IsDashing, "Esquiva não terminou.");
            yield return Steps(12);
            Assert.That(ranged.ShotsFired, Is.Zero);
            Assert.That(motor.DashCharges, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ArcaneMeteorFallsVerticallyAndHitsEachNeighborOnce()
        {
            yield return OpenArena("Mago");
            var first = Dummy(0, -4.6f);
            var second = Dummy(1, -5.5f);
            second.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(.25f, .35f);
            var outside = new GameObject("Alvo fora do impacto").AddComponent<DamageReceiver2D>();
            outside.transform.position = body.position + Vector2.right * 2.5f;
            outside.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * .4f;
            Vector2 destination = first.transform.position;
            yield return CastAt(Key.Q, CombatCommand.ShadowSlash, 4f, destination);
            var falling = player.transform.Find("Meteoro").GetComponent<SpriteRenderer>();
            yield return Until(() => falling.enabled, "O meteoro não apareceu acima do alvo.");
            Vector2 initial = falling.transform.position;
            yield return Steps(6);
            Assert.That(falling.transform.position.x, Is.EqualTo(destination.x).Within(.03f));
            Assert.That(falling.transform.position.y, Is.LessThan(initial.y - .20f));
            Assert.That(falling.transform.position.y, Is.GreaterThan(destination.y));
            Assert.That(first.Health, Is.EqualTo(first.MaxHealth), "O dano ocorreu antes da queda.");
            yield return Until(() => second.Health < second.MaxHealth, "O impacto não causou dano em área.");
            yield return Steps(15);
            Assert.That(first.Health, Is.EqualTo(first.MaxHealth - 17));
            Assert.That(second.Health, Is.EqualTo(second.MaxHealth - 17));
            Assert.That(outside.Health, Is.EqualTo(outside.MaxHealth));
            Assert.That(ranged.ShotsFired, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ElementalPrisonShowsAndRemovesConfiguredSlow()
        {
            yield return OpenArena("Mago");
            var target = Dummy(0, -4.5f);
            var outside = Dummy(1, 3.1f).GetComponent<TrainingEnemy2D>();
            var sentinel = target.GetComponent<TrainingEnemy2D>();
            sentinel.enabled = true;
            yield return CastAt(Key.E, CombatCommand.ScytheDance, 7f, target.transform.position);
            yield return Until(() => sentinel.IsSlowed, "Prisão não aplicou lentidão.");
            Assert.That(sentinel.SpeedMultiplier, Is.EqualTo(.45f).Within(.01f));
            Assert.That(sentinel.transform.Find("Prisão Elemental").GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth));
            Assert.That(outside.IsSlowed, Is.False);
            yield return Until(() => !sentinel.IsSlowed, "A lentidão permaneceu ativa.", 145);
            yield return null;
            Assert.That(sentinel.SpeedMultiplier, Is.EqualTo(1f));
            Assert.That(sentinel.transform.Find("Prisão Elemental").GetComponent<SpriteRenderer>().enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator AstralBlastHasPreparationDamageAndIndependentCooldown()
        {
            yield return OpenArena("Mago");
            var target = Dummy(0, -4.5f);
            var outside = Dummy(1, -8.4f);
            var spec = player.Profile.fatalEclipse;
            Vector2 destination = target.transform.position;
            float hitElapsed = -1f;
            target.DamageResolved += _ => hitElapsed = player.Elapsed;

            PointAt(destination);
            Keys(Key.R);
            yield return Until(() => player.Aim.IsAiming, "Segurar R não abriu a mira.");
            yield return Steps(Mathf.CeilToInt(spec.Preparation / Time.fixedDeltaTime) + 3);
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownRemaining(CombatCommand.FatalEclipse), Is.Zero);
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth), "A mira causou dano antes de confirmar.");

            PointAt(destination);
            Keys();
            Assert.That(player.CurrentAttack, Is.SameAs(spec), "Soltar R deve confirmar o lançamento.");
            Assert.That(player.CooldownRemaining(CombatCommand.FatalEclipse), Is.EqualTo(10f).Within(.07f));
            Assert.That(player.CooldownRemaining(CombatCommand.ShadowSlash), Is.Zero);
            Assert.That(player.CooldownRemaining(CombatCommand.ScytheDance), Is.Zero);
            Vector2 confirmed = player.AttackTarget;
            Assert.That(Vector2.Distance(confirmed, destination), Is.LessThan(.10f));

            PointAt(outside.transform.position);
            Keys(Key.D, Key.Escape);
            var field = player.transform.Find("Área de efeito").GetComponent<SpriteRenderer>();
            yield return Until(() => field.enabled, "Faltou a preparação visual da magia.");
            Assert.That(Vector2.Distance(field.transform.position, confirmed), Is.LessThan(.03f));
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth));
            yield return Until(() => target.Health < target.MaxHealth, "Explosão astral sem dano.");
            Assert.That(hitElapsed, Is.InRange(spec.Preparation, spec.Preparation + 2f * Time.fixedDeltaTime));
            yield return null;
            Assert.That(player.AttackTarget, Is.EqualTo(confirmed));
            Assert.That(Vector2.Distance(field.transform.position, confirmed), Is.LessThan(.03f));
            Assert.That(field.color.a, Is.GreaterThan(.5f), "Faltou o clarão no impacto.");
            Assert.That(player.transform.Find("Meteoro").GetComponent<SpriteRenderer>().enabled, Is.False);
            Keys();
            yield return Until(() => player.CurrentAttack == null, "A explosão não terminou.");
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth - 34));
            Assert.That(outside.Health, Is.EqualTo(outside.MaxHealth));
        }

        [UnityTest]
        public IEnumerator AstralBlastPreviewFollowsCursorAndClampsToEightUnits()
        {
            yield return OpenArena("Mago");
            Vector2 initial = body.position + new Vector2(2f, 1f);
            PointAt(initial);
            Keys(Key.R);
            yield return Until(() => player.Aim.IsAiming, "R não abriu a mira.");
            Assert.That(Vector2.Distance(player.Aim.Target, initial), Is.LessThan(.1f));

            Vector2 moved = body.position + new Vector2(-3f, 2f);
            PointAt(moved);
            yield return Until(() => Vector2.Distance(player.Aim.Target, moved) < .1f, "A área não acompanhou o cursor.");
            var outline = player.transform.Find("Contorno do alvo").GetComponent<LineRenderer>();
            Assert.That(outline.enabled, Is.True);
            Assert.That(Vector2.Distance(outline.transform.position, moved), Is.LessThan(.1f));
            Assert.That(outline.positionCount, Is.EqualTo(4));
            Assert.That(outline.GetPosition(2) - outline.GetPosition(0), Is.EqualTo((Vector3)player.Profile.fatalEclipse.size));

            PointAt(body.position + new Vector2(16f, 12f));
            yield return Until(() => player.Aim.AtMaximumRange, "A mira não sinalizou o alcance máximo.");
            Assert.That(Vector2.Distance(player.Aim.Target, player.transform.position), Is.EqualTo(8f).Within(.03f));
            Keys(Key.R, Key.Escape);
            Keys();
        }

        [UnityTest]
        public IEnumerator AstralBlastEscapeCancelsWithoutCooldownOrDamage()
        {
            yield return OpenArena("Mago");
            var target = Dummy(0, 3.5f);
            PointAt(target.transform.position);
            Keys(Key.R);
            yield return Until(() => player.Aim.IsAiming, "R não iniciou a mira a cancelar.");
            Keys(Key.R, Key.Escape);
            yield return Until(() => !player.Aim.IsAiming, "Esc não cancelou a mira.");
            Keys();
            yield return Steps(32);
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownRemaining(CombatCommand.FatalEclipse), Is.Zero);
            Assert.That(target.Health, Is.EqualTo(target.MaxHealth));
            yield return CastAt(Key.R, CombatCommand.FatalEclipse, 10f, target.transform.position);
        }

        [UnityTest]
        public IEnumerator AstralBlastCooldownRejectsKeyboardAndSkillThree()
        {
            yield return OpenArena("Mago");
            int launched = 0;
            player.AttackStarted += (command, _) =>
            {
                if (command == CombatCommand.FatalEclipse)
                    launched++;
            };
            yield return CastAt(Key.R, CombatCommand.FatalEclipse, 10f, body.position + Vector2.right * 4f);
            yield return Until(() => player.CurrentAttack == null, "A explosão não terminou.");
            Assert.That(player.CooldownRemaining(CombatCommand.FatalEclipse), Is.GreaterThan(0f));

            Keys(Key.R);
            yield return Steps(3);
            Assert.That(player.Aim.IsAiming, Is.False);
            Keys();

            touch = InputSystem.AddDevice<Touchscreen>();
            Vector2 button = Center(FindTargetButton("<Gamepad>/leftTrigger"));
            QueueTouch(3, TouchPhase.Began, button);
            yield return Steps(3);
            Assert.That(player.Aim.IsDragging, Is.False);
            QueueTouch(3, TouchPhase.Ended, button);
            yield return Steps(3);
            Assert.That(launched, Is.EqualTo(1));
            Assert.That(player.CurrentAttack, Is.Null);
        }

        [UnityTest]
        public IEnumerator AstralBlastSkillThreeDragsAndConfirmsWhileJoystickMoves()
        {
            yield return OpenArena("Mago");
            touch = InputSystem.AddDevice<Touchscreen>();
            var stick = Object.FindFirstObjectByType<OnScreenStick>();
            Vector2 stickCenter = Center(stick);
            Vector2 stickRight = stickCenter + Vector2.right * stick.movementRange * stick.GetComponentInParent<Canvas>().scaleFactor;
            Vector2 button = Center(FindTargetButton("<Gamepad>/leftTrigger"));
            QueueTouch(1, TouchPhase.Began, stickCenter);
            yield return null;
            yield return null;
            QueueTouch(1, TouchPhase.Moved, stickRight);
            QueueTouch(2, TouchPhase.Began, button);
            yield return Until(() => player.Aim.IsDragging && body.linearVelocity.x > .2f,
                "O joystick e a Skill 3 não responderam simultaneamente.");
            Vector2 initial = player.Aim.Target;
            Vector2 dragged = button + Vector2.up * (Screen.height * .12f);
            QueueTouch(2, TouchPhase.Moved, dragged);
            yield return Until(() => player.Aim.Target.y > initial.y + .5f, "O arrasto não moveu a Explosão Astral.");
            Assert.That(player.CooldownRemaining(CombatCommand.FatalEclipse), Is.Zero);
            Vector2 aimed = player.Aim.Target;
            QueueTouch(2, TouchPhase.Ended, dragged);
            yield return Until(() => player.CurrentAttack == player.Profile.fatalEclipse, "Soltar a Skill 3 não confirmou.");
            Assert.That(Vector2.Distance(player.AttackTarget, aimed), Is.LessThan(.35f));
            Assert.That(body.linearVelocity.x, Is.GreaterThan(.2f));
            Assert.That(player.CooldownRemaining(CombatCommand.FatalEclipse), Is.GreaterThan(9f));
            QueueTouch(1, TouchPhase.Ended, stickRight);
        }

        [UnityTest]
        public IEnumerator AstralBlastSkillThreeCancelsInRedZoneWithoutCooldown()
        {
            yield return OpenArena("Mago");
            touch = InputSystem.AddDevice<Touchscreen>();
            Vector2 button = Center(FindTargetButton("<Gamepad>/leftTrigger"));
            QueueTouch(3, TouchPhase.Began, button);
            yield return Until(() => player.Aim.IsDragging, "A Skill 3 não abriu a mira.");
            var zone = GameObject.Find("Área de cancelar mira").GetComponent<RectTransform>();
            Vector2 cancelPoint = Center(zone);
            QueueTouch(3, TouchPhase.Moved, cancelPoint);
            yield return Until(() => player.Aim.OverCancelZone, "O arrasto não alcançou a região vermelha.");
            QueueTouch(3, TouchPhase.Ended, cancelPoint);
            yield return Until(() => !player.Aim.IsAiming, "Soltar na região vermelha não cancelou.");
            yield return Steps(4);
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownRemaining(CombatCommand.FatalEclipse), Is.Zero);
        }

        [UnityTest]
        public IEnumerator ArcherTouchAimsAndFiresOnceWhileJoystickAndJumpRemainIndependent()
        {
            yield return OpenArena("Arqueiro");
            yield return BeginMultitouch();
            yield return Until(() => player.BasicAim.IsAiming && body.linearVelocity.x > .2f,
                "Joystick e mira por toque não responderam juntos.");
            Vector2 dragged = attackTouch + Vector2.up * (Screen.height * .14f);
            QueueTouch(2, TouchPhase.Moved, dragged);
            yield return Until(() => Vector2.Dot(player.BasicAim.Direction, Vector2.up) > .99f, "O dedo de ataque não mudou a direção.");
            var jump = Object.FindFirstObjectByType<TouchControls2D>().GetComponentsInChildren<OnScreenButton>()
                .Single(button => button.controlPath == "<Gamepad>/buttonSouth");
            Vector2 jumpPoint = Center(jump);
            QueueTouch(3, TouchPhase.Began, jumpPoint);
            yield return Until(() => body.linearVelocity.y > 1f, "O terceiro toque não pulou.");
            Assert.That(Vector2.Dot(player.BasicAim.Direction, Vector2.up), Is.GreaterThan(.99f));
            Assert.That(ranged.ShotsFired, Is.Zero);
            QueueTouch(3, TouchPhase.Ended, jumpPoint);
            ReleaseTouches(dragged);
            yield return Until(() => ranged.ShotsFired == 1, "A soltura do ataque não disparou.");
            Assert.That(Vector2.Dot(FirstProjectile().Find("Forma").right, Vector2.up), Is.GreaterThan(.99f));
            yield return Steps(23);
            Assert.That(ranged.ShotsFired, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MageTouchInsideDeadZoneFallsBackToFacingAndFiresOnce()
        {
            yield return OpenArena("Mago");
            yield return BeginMultitouch();
            yield return Until(() => player.BasicAim.IsAiming && body.linearVelocity.x > .2f,
                "Toque prolongado não moveu e mirou.");
            Vector2 jitter = attackTouch + new Vector2(1f, 1f);
            QueueTouch(2, TouchPhase.Moved, jitter);
            yield return Steps(3);
            Assert.That(player.BasicAim.Direction, Is.EqualTo(Vector2.right));
            Assert.That(ranged.ShotsFired, Is.Zero);
            ReleaseTouches(jitter);
            yield return Until(() => ranged.ShotsFired == 1, "O ataque por toque não saiu.");
            Assert.That(player.CurrentAttack, Is.SameAs(player.Profile.basicCombo[0]));
            yield return Steps(23);
            Assert.That(ranged.ShotsFired, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MageQuickTouchFiresOnceAndCanceledTouchDoesNotFire()
        {
            yield return OpenArena("Mago");
            touch = InputSystem.AddDevice<Touchscreen>();
            Canvas.ForceUpdateCanvases();
            Vector2 button = Center(Object.FindFirstObjectByType<BasicAimButton>());
            QueueTouch(11, TouchPhase.Began, button);
            yield return null;
            yield return null;
            QueueTouch(11, TouchPhase.Ended, button);
            yield return Until(() => ranged.ShotsFired == 1, "O toque rápido não disparou.");
            Assert.That(Vector2.Dot(FirstProjectile().Find("Forma").right, Vector2.right), Is.GreaterThan(.99f));

            yield return Until(() => player.CurrentAttack == null, "A centelha ainda está ativa.");
            QueueTouch(12, TouchPhase.Began, button);
            yield return Until(() => player.BasicAim.IsAiming, "O segundo toque não entrou em mira.");
            QueueTouch(12, TouchPhase.Canceled, button);
            yield return Until(() => !player.BasicAim.IsAiming, "O cancelamento do toque deixou a mira presa.");
            yield return Steps(20);
            Assert.That(ranged.ShotsFired, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator KeyboardPreviewDoesNotAttackOrStartCooldownWhileHeld()
        {
            yield return OpenArena("Arqueiro");
            PointAt(body.position + Vector2.right * 4f);
            Keys(Key.E);
            yield return Until(() => player.Aim.IsAiming, "Segurar E não iniciou a mira.");
            yield return Steps(13);
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownRemaining(CombatCommand.ScytheDance), Is.Zero);
            Assert.That(player.transform.Find("Alcance da mira").GetComponent<LineRenderer>().enabled, Is.True);
            MouseButton(true);
            yield return Steps(8);
            MouseButton(false);
            Assert.That(ranged.ShotsFired, Is.Zero, "O clique básico interferiu enquanto a mira estava aberta.");
            Keys();
            yield return Until(() => player.CurrentCommand == CombatCommand.ScytheDance, "Soltar E não confirmou.");
        }

        [UnityTest]
        public IEnumerator CursorMovesWorldTargetAndClampsItToTheCircularRange()
        {
            yield return OpenArena("Mago");
            Vector2 initial = body.position + new Vector2(3f, 1f);
            PointAt(initial);
            Keys(Key.Q);
            yield return Until(() => player.Aim.IsAiming, "Q não abriu a mira do meteoro.");
            Assert.That(Vector2.Distance(player.Aim.Target, initial), Is.LessThan(.1f));
            Vector2 far = body.position + new Vector2(15f, 10f);
            PointAt(far);
            yield return Until(() => player.Aim.AtMaximumRange, "A mira não atingiu o limite.");
            Vector2 difference = player.Aim.Target - (Vector2)player.transform.position;
            Assert.That(difference.magnitude, Is.EqualTo(player.Profile.shadowSlash.aimRange).Within(.08f));
            Assert.That(difference.y, Is.GreaterThan(1f));
            Assert.That(difference.x, Is.GreaterThan(1f));
            Keys();
            yield return Until(() => player.CurrentAttack != null, "Soltar Q não iniciou o ataque.");
        }

        [UnityTest]
        public IEnumerator ConfirmedAreaStaysInWorldAsThePlayerMoves()
        {
            yield return OpenArena("Arqueiro");
            Vector2 location = body.position + new Vector2(4.2f, 1.1f);
            yield return CastAt(Key.E, CombatCommand.ScytheDance, 7f, location);
            Assert.That(Vector2.Distance(player.AttackTarget, location), Is.LessThan(.16f));
            Vector2 fixedTarget = player.AttackTarget;
            float startingX = body.position.x;
            Keys(Key.D);
            yield return Until(() => body.position.x >= startingX + 1f, "A chuva bloqueou a movimentação.");
            Assert.That(player.AttackTarget, Is.EqualTo(fixedTarget));
            Keys();
            yield return null; // Read the marker after the renderer follows the physics tick.
            Assert.That(Vector2.Distance(player.transform.Find("Área de efeito").position, fixedTarget), Is.LessThan(.05f));
        }

        [UnityTest]
        public IEnumerator EscapeCancelsAndReleaseCannotTriggerTheSkill()
        {
            yield return OpenArena("Mago");
            PointAt(body.position + Vector2.right * 4f);
            Keys(Key.Q);
            yield return Until(() => player.Aim.IsAiming, "Faltou a mira a cancelar.");
            Keys(Key.Q, Key.Escape);
            yield return Until(() => !player.Aim.IsAiming, "Esc não cancelou a mira.");
            Keys();
            yield return Steps(10);
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownRemaining(CombatCommand.ShadowSlash), Is.Zero);
            yield return CastAt(Key.Q, CombatCommand.ShadowSlash, 4f, body.position + Vector2.left * 3f);
        }

        [UnityTest]
        public IEnumerator CooldownRejectsBothKeyboardAndTouchAiming()
        {
            yield return OpenArena("Arqueiro");
            int launched = 0;
            player.AttackStarted += (_, _) => launched++;
            yield return CastAt(Key.E, CombatCommand.ScytheDance, 7f, body.position + Vector2.right * 3f);
            Keys(Key.E);
            yield return Steps(4);
            Assert.That(player.Aim.IsAiming, Is.False);
            Keys();

            Vector2 button = Center(FindTargetButton("<Gamepad>/leftShoulder"));
            touch = InputSystem.AddDevice<Touchscreen>();
            QueueTouch(91, TouchPhase.Began, button);
            yield return Steps(4);
            Assert.That(player.Aim.IsAiming, Is.False);
            QueueTouch(91, TouchPhase.Ended, button);
            yield return Steps(6);
            Assert.That(launched, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator VirtualJoystickMovesWhileSecondTouchDragsAndCasts()
        {
            yield return OpenArena("Arqueiro");
            touch = InputSystem.AddDevice<Touchscreen>();
            var stick = Object.FindFirstObjectByType<OnScreenStick>();
            Vector2 stickCenter = Center(stick);
            Vector2 stickRight = stickCenter + Vector2.right * stick.movementRange * stick.GetComponentInParent<Canvas>().scaleFactor;
            Vector2 button = Center(FindTargetButton("<Gamepad>/leftShoulder"));
            QueueTouch(1, TouchPhase.Began, stickCenter);
            yield return null;
            yield return null;
            QueueTouch(1, TouchPhase.Moved, stickRight);
            QueueTouch(2, TouchPhase.Began, button);
            yield return Until(() => player.Aim.IsDragging && body.linearVelocity.x > .2f,
                "O joystick deixou de responder com o segundo toque na mira.");
            Vector2 initial = player.Aim.Target;
            Vector2 dragged = button + Vector2.up * (Screen.height * .12f);
            QueueTouch(2, TouchPhase.Moved, dragged);
            yield return Until(() => player.Aim.Target.y > initial.y + .5f, "O arrasto relativo não moveu o alvo.");
            Vector2 aimed = player.Aim.Target;
            Assert.That(player.CooldownRemaining(CombatCommand.ScytheDance), Is.Zero);
            QueueTouch(2, TouchPhase.Ended, dragged);
            yield return Until(() => player.CurrentCommand == CombatCommand.ScytheDance, "A soltura por toque não lançou a chuva.");
            Assert.That(Vector2.Distance(player.AttackTarget, aimed), Is.LessThan(.35f));
            Assert.That(body.linearVelocity.x, Is.GreaterThan(.2f));
            QueueTouch(1, TouchPhase.Ended, stickRight);
        }

        [UnityTest]
        public IEnumerator DraggingIntoCancelZoneAndReleasingCostsNothing()
        {
            yield return OpenArena("Mago");
            touch = InputSystem.AddDevice<Touchscreen>();
            Vector2 button = Center(FindTargetButton("<Gamepad>/buttonNorth"));
            QueueTouch(13, TouchPhase.Began, button);
            yield return Until(() => player.Aim.IsDragging, "O botão não iniciou a mira do meteoro.");
            var zone = GameObject.Find("Área de cancelar mira").GetComponent<RectTransform>();
            Vector2 cancelPoint = Center(zone);
            QueueTouch(13, TouchPhase.Moved, cancelPoint);
            yield return Until(() => player.Aim.OverCancelZone, "A região de cancelamento não reconheceu o toque.");
            QueueTouch(13, TouchPhase.Ended, cancelPoint);
            yield return Until(() => !player.Aim.IsAiming, "A mira por toque não foi cancelada.");
            yield return Steps(10);
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownRemaining(CombatCommand.ShadowSlash), Is.Zero);
        }

        [UnityTest]
        public IEnumerator KeyboardAndTouchConfirmThroughTheSameTargetedSkill()
        {
            yield return OpenArena("Mago");
            touch = InputSystem.AddDevice<Touchscreen>();
            Vector2 button = Center(FindTargetButton("<Gamepad>/leftShoulder"));
            QueueTouch(33, TouchPhase.Began, button);
            yield return Until(() => player.Aim.IsDragging, "O toque não abriu a mira da prisão.");
            Vector2 destination = player.Aim.Target;
            QueueTouch(33, TouchPhase.Ended, button);
            yield return Until(() => player.CurrentCommand == CombatCommand.ScytheDance, "Soltar toque não lançou a prisão.");
            Assert.That(player.CurrentAttack, Is.SameAs(player.Profile.scytheDance));
            Assert.That(Vector2.Distance(player.AttackTarget, destination), Is.LessThan(.08f));
            float touchCooldown = player.CooldownRemaining(CombatCommand.ScytheDance);

            yield return OpenArena("Mago");
            yield return CastAt(Key.E, CombatCommand.ScytheDance, 7f, destination);
            Assert.That(player.CurrentAttack, Is.SameAs(player.Profile.scytheDance));
            Assert.That(Vector2.Distance(player.AttackTarget, destination), Is.LessThan(.16f));
            Assert.That(player.CooldownRemaining(CombatCommand.ScytheDance), Is.EqualTo(touchCooldown).Within(.08f));
        }

        [UnityTest]
        public IEnumerator CanceledOperatingSystemTouchNeverReleasesASpell()
        {
            yield return OpenArena("Mago");
            touch = InputSystem.AddDevice<Touchscreen>();
            Vector2 button = Center(FindTargetButton("<Gamepad>/buttonNorth"));
            QueueTouch(44, TouchPhase.Began, button);
            yield return Until(() => player.Aim.IsDragging, "O toque não abriu a mira.");
            QueueTouch(44, TouchPhase.Canceled, button);
            yield return Until(() => !player.Aim.IsAiming, "Um toque cancelado deixou a mira presa.");
            yield return Steps(10);
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownRemaining(CombatCommand.ShadowSlash), Is.Zero);
        }

        private IEnumerator OpenSelection()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(SelectionPath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
        }

        private IEnumerator OpenArena(string className)
        {
            yield return OpenSelection();
            yield return EnterArena(className);
        }

        private IEnumerator EnterArena(string className)
        {
            FindButton("Selecionar " + className).onClick.Invoke();
            Assert.That(ClassSelection2D.SelectedClass.displayName, Is.EqualTo(className));
            FindButton("Entrar na arena").onClick.Invoke();
            yield return Until(() => SceneManager.GetActiveScene().name == "ClassArena", "A arena não foi carregada.");
            arena = Object.FindFirstObjectByType<ClassArena2D>();
            Assert.That(arena.CurrentClass.displayName, Is.EqualTo(className));
            player = arena.Player;
            motor = player.GetComponent<PlayerMotor2D>();
            body = player.GetComponent<Rigidbody2D>();
            ranged = player.GetComponent<RangedAttacks2D>();
            enemies = Object.FindObjectsByType<TrainingEnemy2D>(FindObjectsSortMode.None)
                .OrderBy(enemy => enemy.transform.position.x).ToArray();
            Assert.That(enemies.Length, Is.EqualTo(2));
            yield return Until(() => motor.IsGrounded, "O jogador não pousou na arena.");
        }

        private static Button FindButton(string name) => GameObject.Find(name).GetComponent<Button>();

        private static Transform FirstProjectile() => SceneManager.GetActiveScene().GetRootGameObjects()
            .Single(root => root.name.EndsWith(" • Projéteis", StringComparison.Ordinal)).transform.GetChild(0);

        private static DragAimButton FindTargetButton(string controlPath)
        {
            Canvas.ForceUpdateCanvases();
            return Object.FindObjectsByType<DragAimButton>(FindObjectsSortMode.None)
                .Single(button => button.GetComponent<OnScreenButton>().controlPath == controlPath);
        }

        private IEnumerator CastAt(Key key, CombatCommand command, float cooldown, Vector2 target)
        {
            PointAt(target);
            Keys(key);
            yield return Until(() => player.Aim.IsAiming, key + " não iniciou a mira.");
            PointAt(target);
            Keys();
            yield return Until(() => player.CurrentAttack != null && player.CurrentCommand == command, key + " não lançou ao soltar.");
            Assert.That(player.CooldownRemaining(command), Is.EqualTo(cooldown).Within(.07f));
        }

        private IEnumerator Cast(Key key, CombatCommand command, float cooldown)
        {
            Keys(key);
            yield return Until(() => player.CurrentAttack != null && player.CurrentCommand == command, key + " não executou.");
            Keys();
            Assert.That(player.CooldownRemaining(command), Is.EqualTo(cooldown).Within(.07f));
        }

        private DamageReceiver2D Dummy(int index, float offset) => DummyAt(index, body.position + Vector2.right * offset);

        private DamageReceiver2D DummyAt(int index, Vector2 position)
        {
            var enemy = enemies[index];
            enemy.enabled = false;
            var rigidbody = enemy.GetComponent<Rigidbody2D>();
            rigidbody.linearVelocity = Vector2.zero;
            rigidbody.constraints = RigidbodyConstraints2D.FreezeAll;
            rigidbody.position = position;
            enemy.transform.position = rigidbody.position;
            Physics2D.SyncTransforms();
            return enemy.GetComponent<DamageReceiver2D>();
        }

        private void SolidAt(float distance)
        {
            var wall = new GameObject("Obstáculo de teste");
            wall.transform.position = body.position + Vector2.right * distance;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(.22f, 2f);
            Physics2D.SyncTransforms();
        }

        private void MouseButton(bool pressed, Vector2? world = null)
        {
            Vector2 screenPoint = world.HasValue ? Camera.main.WorldToScreenPoint(world.Value)
                : new Vector2(Screen.width * .5f, Screen.height * .5f);
            var state = new MouseState { position = screenPoint };
            if (pressed)
                state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, state);
            InputSystem.Update();
        }

        private void PointAt(Vector2 position)
        {
            Vector2 screenPoint = Camera.main.WorldToScreenPoint(position);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screenPoint });
            InputSystem.Update();
        }

        private void Keys(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        private Vector2 moveTouch;
        private Vector2 attackTouch;

        private IEnumerator BeginMultitouch()
        {
            touch = InputSystem.AddDevice<Touchscreen>();
            var controls = Object.FindFirstObjectByType<TouchControls2D>();
            var stick = controls.GetComponentInChildren<OnScreenStick>();
            var attack = controls.GetComponentsInChildren<OnScreenButton>()
                .Single(button => button.controlPath == "<Gamepad>/buttonWest");
            Canvas.ForceUpdateCanvases();
            Vector2 center = Center(stick);
            moveTouch = center + Vector2.right * stick.movementRange * stick.GetComponentInParent<Canvas>().scaleFactor;
            attackTouch = Center(attack);
            QueueTouch(1, TouchPhase.Began, center);
            yield return null;
            yield return null;
            QueueTouch(1, TouchPhase.Moved, moveTouch);
            QueueTouch(2, TouchPhase.Began, attackTouch);
        }

        private void ReleaseTouches(Vector2? aimPosition = null)
        {
            QueueTouch(2, TouchPhase.Ended, aimPosition ?? attackTouch);
            QueueTouch(1, TouchPhase.Ended, moveTouch);
        }

        private static Vector2 Center(Component control)
        {
            var rect = (RectTransform)control.transform;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        private void QueueTouch(int id, TouchPhase phase, Vector2 position) =>
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = id, phase = phase, position = position });

        private static IEnumerator Steps(int count)
        {
            for (int index = 0; index < count; index++)
                yield return Tick;
        }

        private static IEnumerator Until(Func<bool> condition, string failure, int maxSteps = 100)
        {
            for (int index = 0; index < maxSteps && !condition(); index++)
                yield return Tick;
            Assert.That(condition(), Is.True, failure);
        }
    }
}
#endif
