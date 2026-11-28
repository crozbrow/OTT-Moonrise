#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OttMoonrise.Movement.Tests
{
    public sealed class MovementPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/MovementTest.unity";
        private static readonly WaitForFixedUpdate FixedStep = new WaitForFixedUpdate();

        private PlayerMotor2D player;
        private Rigidbody2D body;
        private Keyboard keyboard;
        private Touchscreen touchscreen;
        private InputSettings inputSettings;
        private InputSettings.EditorInputBehaviorInPlayMode originalEditorInputBehavior;
        private InputSettings.BackgroundBehavior originalBackgroundBehavior;
        private float originalFixedStep;
        private MovementSettings testSettings;

        [UnitySetUp]
        public IEnumerator LoadTestCourse()
        {
            originalFixedStep = Time.fixedDeltaTime;
            inputSettings = InputSystem.settings;
            originalEditorInputBehavior = inputSettings.editorInputBehaviorInPlayMode;
            originalBackgroundBehavior = inputSettings.backgroundBehavior;
            // Pipeline runs can execute with the Game view unfocused.
            inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode
                .AllDeviceInputAlwaysGoesToGameView;
            inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            Assert.That(keyboard.enabled, Is.True, "The test keyboard must be enabled without Game view focus.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            player = UnityEngine.Object.FindFirstObjectByType<PlayerMotor2D>();
            Assert.That(player, Is.Not.Null);
            body = player.GetComponent<Rigidbody2D>();
            yield return Until(() => player.IsGrounded, "The player did not settle on the runway.");
        }

        [TearDown]
        public void RestoreTestState()
        {
            if (keyboard != null && keyboard.added)
                InputSystem.RemoveDevice(keyboard);
            if (touchscreen != null && touchscreen.added)
                InputSystem.RemoveDevice(touchscreen);
            if (inputSettings != null)
            {
                inputSettings.editorInputBehaviorInPlayMode = originalEditorInputBehavior;
                inputSettings.backgroundBehavior = originalBackgroundBehavior;
            }
            Time.fixedDeltaTime = originalFixedStep;
            if (testSettings != null)
                UnityEngine.Object.Destroy(testSettings);
        }

        [UnityTest]
        public IEnumerator WalkSprintBrakeAndFaceBothWays()
        {
            float spawnX = body.position.x;
            Send(Key.D);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.InRange(0.1f, 4f));
            yield return Until(() => body.linearVelocity.x > 5.4f, "Walk speed was not reached.");
            Assert.That(body.position.x, Is.GreaterThan(spawnX));

            Send(Key.D, Key.RightShift);
            yield return Until(() => body.linearVelocity.x > 8.4f, "Sprint speed was not reached.");
            Send();
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.InRange(0.1f, 8.4f));
            yield return Until(() => Mathf.Abs(body.linearVelocity.x) < 0.05f, "The player did not brake.");

            Send(Key.LeftArrow);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.LessThan(0f));
            Assert.That(player.FacingDirection, Is.EqualTo(-1));
            Assert.That(player.transform.Find("Visual").localScale.x, Is.LessThan(0f));
        }

        [UnityTest]
        public IEnumerator HoldingJumpReachesHigherApex()
        {
            Send(Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.GreaterThan(6f));
            yield return Until(() => body.linearVelocity.y <= 0f, "The held jump did not reach its apex.");
            float fullApex = body.position.y;

            Send();
            yield return Until(() => player.IsGrounded, "The player did not land.");
            Send(Key.Space);
            yield return FixedStep;
            Send();
            yield return Until(() => body.linearVelocity.y <= 0f, "The tap jump did not reach its apex.");
            Assert.That(fullApex - body.position.y, Is.GreaterThan(1f));
        }

        [UnityTest]
        public IEnumerator CoyoteJumpWorksJustAfterLeavingLedge()
        {
            yield return WalkOffDashGap();
            Send(Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.GreaterThan(6f));
        }

        [UnityTest]
        public IEnumerator CoyoteJumpExpiresBeforeLanding()
        {
            yield return WalkOffDashGap();
            Send();
            yield return Steps(8);
            Assert.That(player.IsGrounded, Is.False);
            Send(Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
        }

        [UnityTest]
        public IEnumerator BufferedTapJumpsOnLandingEvenAfterRelease()
        {
            Send(Key.Space);
            yield return Until(() => body.linearVelocity.y > 0f, "The setup jump did not start.");
            yield return Until(() => body.position.y < 1.65f && body.linearVelocity.y < 0f,
                "The player did not approach the runway.");

            Send();
            Send(Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
            Send();
            yield return Until(() => body.linearVelocity.y > 2f, "The jump buffered before landing was lost.", 8);
            Assert.That(body.linearVelocity.y, Is.LessThan(7f));
        }

        [UnityTest]
        public IEnumerator SlidesAndJumpsAwayFromBothWalls()
        {
            Place(18.71f, 2.1f);
            Send(Key.D);
            yield return Until(() => player.IsWallSliding, "The right wall did not enter wall slide.");
            Assert.That(body.linearVelocity.y, Is.InRange(-2.85f, 0f));
            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.LessThan(-8f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));
            Assert.That(player.FacingDirection, Is.EqualTo(-1));

            Send(Key.A, Key.Space);
            yield return Until(() => body.linearVelocity.y <= 0f, "The first wall jump did not reach its apex.");
            Send(Key.A);
            yield return Until(() => player.IsWallSliding, "The player did not slide on the opposite wall.");
            Send(Key.D, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.GreaterThan(8f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));
            Assert.That(player.FacingDirection, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DirectionalWallJumpWorksAfterReversingInput([Values(-1, 1)] int wallSide)
        {
            yield return SetUpWallSlide(wallSide);
            var collider = player.GetComponent<Collider2D>();
            var wall = CourseWall(wallSide);
            Key away = wallSide < 0 ? Key.D : Key.A;

            Send(away);
            yield return Until(() => !collider.IsTouching(wall), "Reversing input did not break wall contact.", 3);
            yield return FixedStep;
            Assert.That(player.IsWallSliding, Is.False);
            Assert.That(player.IsGrounded, Is.False);

            Send(away, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x * -wallSide, Is.GreaterThan(8f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));
            Assert.That(player.FacingDirection, Is.EqualTo(-wallSide));
        }

        [UnityTest]
        public IEnumerator DirectionalWallJumpWorksWithoutSlideAndKeepsItsImpulse()
        {
            yield return SetUpWallSlide(1);
            Send();
            yield return FixedStep;
            Assert.That(player.IsWallSliding, Is.False);
            Assert.That(player.GetComponent<Collider2D>().IsTouching(CourseWall(1)), Is.True);

            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.LessThan(-8f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));

            Send(Key.D, Key.Space);
            yield return Steps(4);
            Assert.That(body.linearVelocity.x, Is.EqualTo(-10f).Within(0.1f));
            yield return Until(() => body.linearVelocity.x > 0.5f, "Normal steering did not return after the impulse.", 20);
        }

        [UnityTest]
        public IEnumerator WallJumpsAlternateWithDirectionChangesAndGainHeight()
        {
            yield return SetUpWallSlide(1);
            float firstWallHeight = body.position.y;
            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.LessThan(-8f));

            var collider = player.GetComponent<Collider2D>();
            yield return Until(() => collider.IsTouching(CourseWall(-1)), "The first jump did not reach the left wall.");
            Send(Key.A);
            yield return FixedStep;
            float secondWallHeight = body.position.y;
            Assert.That(secondWallHeight, Is.GreaterThan(firstWallHeight + 1f));

            Send(Key.D, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.x, Is.GreaterThan(8f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));
            yield return Until(() => body.position.y > secondWallHeight + 1f, "The second wall jump did not gain height.");
        }

        [UnityTest]
        public IEnumerator WallCoyoteTimeExpiresAwayFromTheWall()
        {
            yield return SetUpWallSlide(1);
            Send(Key.A);
            yield return Steps(8);
            Assert.That(player.IsGrounded, Is.False);
            Assert.That(player.GetComponent<Collider2D>().IsTouching(CourseWall(1)), Is.False);
            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.LessThan(0f));
        }

        [UnityTest]
        public IEnumerator WallJumpConsumesThePreviousWallContact()
        {
            yield return SetUpWallSlide(1);
            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));

            Send(Key.A);
            yield return FixedStep;
            Assert.That(player.GetComponent<Collider2D>().IsTouching(CourseWall(1)), Is.False);
            float releasedJumpSpeed = body.linearVelocity.y;
            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.LessThan(releasedJumpSpeed));
        }

        [UnityTest]
        public IEnumerator WallContactRequiresDirectionAwayFromIt(
            [Values(-1, 1)] int wallSide, [Values(-1, 0, 1)] int direction)
        {
            yield return SetUpWallSlide(wallSide);
            yield return Steps(4);
            if (direction == 0)
                Send(Key.Space);
            else
                Send(direction < 0 ? Key.A : Key.D, Key.Space);

            yield return FixedStep;
            if (direction == -wallSide)
            {
                Assert.That(body.linearVelocity.x * direction, Is.GreaterThan(8f));
                Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));
                yield break;
            }

            Assert.That(body.linearVelocity.y, Is.LessThanOrEqualTo(0f));
            Send(wallSide < 0 ? Key.D : Key.A, Key.Space);
            yield return Steps(2);
            Assert.That(body.linearVelocity.y, Is.LessThanOrEqualTo(0f),
                "Changing direction while holding Jump must not revive a rejected wall jump.");
        }

        [UnityTest]
        public IEnumerator WallJumpUsesDirectionAtPressBeforeTheNextPhysicsStep()
        {
            yield return SetUpWallSlide(1);
            yield return Steps(4);
            Send();
            Send(Key.Space);
            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.LessThanOrEqualTo(0f));
        }

        [UnityTest]
        public IEnumerator RejectedWallJumpCanStillBufferAGroundJump()
        {
            yield return SetUpWallSlide(1);
            yield return Until(() => body.position.y < 0.81f, "The slide did not approach the ground.");
            Send(Key.D, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.LessThanOrEqualTo(0f));
            yield return Until(() => body.linearVelocity.y > 6f, "The landing jump buffer was discarded.", 8);
        }

        [UnityTest]
        public IEnumerator SimultaneousWallContactsDoNotLaunchThePlayer()
        {
            var collider = player.GetComponent<Collider2D>();
            float halfWidth = collider.bounds.extents.x;
            var left = AddTestWall(-11f - halfWidth - 0.23f + 0.01f);
            var right = AddTestWall(-11f + halfWidth + 0.23f - 0.01f);
            Place(-11f, 2.4f);
            yield return Steps(7);
            Assert.That(collider.IsTouching(left) && collider.IsTouching(right), Is.True);

            Send(Key.D, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.LessThanOrEqualTo(0f));
        }

        [UnityTest]
        public IEnumerator GroundDashHasBurstAndBoundedDistance()
        {
            float startX = body.position.x;
            float maximum = player.GetComponent<Collider2D>().bounds.size.x * 5f;
            Send(Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Assert.That(body.linearVelocity.x, Is.GreaterThan(16f));
            Send();
            yield return Steps(5);
            Assert.That(player.IsDashing, Is.True);
            yield return Until(() => !player.IsDashing, "The ground dash failed to end.", 6);
            Assert.That(body.position.x - startX, Is.EqualTo(maximum).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator SingleChargeRestoresFullAtTheOriginalDeadline()
        {
            Assert.That(player.MaxDashCharges, Is.EqualTo(2));
            Assert.That(player.DashCharges, Is.EqualTo(2));
            Assert.That(player.IsDashRecharging, Is.False);
            Assert.That(player.DashCooldownRemaining, Is.Zero);
            double startedAt = 0d;
            player.DashStarted += () => startedAt = Time.fixedTimeAsDouble;
            Send(Key.J);
            yield return FixedStep;
            Assert.That(player.DashCharges, Is.EqualTo(1));
            Assert.That(player.IsDashRecharging, Is.True);
            Assert.That(player.DashCooldownRemaining, Is.EqualTo(2f).Within(Time.fixedDeltaTime));

            // A press during the first burst must neither start nor queue the second dash.
            Send();
            yield return FixedStep;
            Send(Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.DashCharges, Is.EqualTo(1));
            Send();
            yield return Until(() => !player.IsDashing, "The ground dash failed to end.");
            yield return CheckRefillDeadline(startedAt, 1);
        }

        [UnityTest]
        public IEnumerator SecondChargeDoesNotExtendCooldownAndThirdDashIsBlocked()
        {
            double startedAt = 0d;
            player.DashStarted += () =>
            {
                if (startedAt == 0d)
                    startedAt = Time.fixedTimeAsDouble;
            };
            Send(Key.J);
            yield return FixedStep;
            Assert.That(player.DashCharges, Is.EqualTo(1));
            Send();
            yield return Until(() => !player.IsDashing, "The first dash failed to end.");
            yield return Steps(20);
            float remaining = player.DashCooldownRemaining;

            Send(Key.A, Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.DashCharges, Is.Zero);
            Assert.That(player.DashCooldownRemaining, Is.LessThan(remaining));
            Assert.That(body.linearVelocity.x, Is.LessThan(-16f));
            Send();
            yield return Until(() => !player.IsDashing, "The second dash failed to end.");

            Send(Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.False);
            Assert.That(player.DashCharges, Is.Zero);
            Send();
            yield return CheckRefillDeadline(startedAt, 0);

            Send(Key.D, Key.J);
            yield return FixedStep;
            Assert.That(player.DashCharges, Is.EqualTo(1));
            Assert.That(player.DashCooldownRemaining, Is.EqualTo(2f).Within(Time.fixedDeltaTime));
        }

        [UnityTest]
        public IEnumerator TwoAirDashesWorkInTheSameJumpAndLandingDoesNotRefill()
        {
            Send(Key.Space);
            yield return Steps(10);
            Assert.That(player.IsGrounded, Is.False);
            Send(Key.Space, Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Assert.That(body.linearVelocity.y, Is.EqualTo(0f).Within(0.01f));
            Assert.That(player.DashCharges, Is.EqualTo(1));
            Send(Key.Space);
            yield return Until(() => !player.IsDashing, "The air dash failed to end.");
            Assert.That(player.IsGrounded, Is.False);
            Send(Key.A, Key.Space, Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.IsGrounded, Is.False);
            Assert.That(player.DashCharges, Is.Zero);

            Send();
            yield return Until(() => player.IsGrounded, "The player did not land after the air dash.");
            Assert.That(player.IsDashRecharging, Is.True);
            Assert.That(player.DashCharges, Is.Zero);
        }

        [UnityTest]
        public IEnumerator WallJumpKeepsChargesAndAllowsAnImmediateDash()
        {
            Send(Key.J);
            yield return FixedStep;
            Send();
            yield return Until(() => !player.IsDashing, "The setup dash failed to end.");
            Place(18.71f, 2.1f);
            Send(Key.D);
            yield return Until(() => player.IsWallSliding, "The player did not slide on the right wall.");
            Assert.That(player.DashCharges, Is.EqualTo(1));

            Send(Key.A, Key.Space);
            yield return FixedStep;
            Assert.That(body.linearVelocity.y, Is.GreaterThan(8f));
            Assert.That(player.DashCharges, Is.EqualTo(1));
            Assert.That(player.IsDashRecharging, Is.True);
            Send(Key.Space, Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Assert.That(body.linearVelocity.x, Is.LessThan(-16f), "No-input dash should use the wall-jump facing.");
            Assert.That(player.DashCharges, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DashDistanceUsesWorldWidthAtDifferentPhysicsSteps()
        {
            var collider = player.GetComponent<BoxCollider2D>();
            Time.fixedDeltaTime = 0.013f;
            player.transform.localScale = new Vector3(1.25f, 1f, 1f);
            Place(-11f, 1f);
            float firstWidth = collider.bounds.size.x;
            Assert.That(firstWidth, Is.EqualTo(0.8f).Within(0.001f));
            yield return VerifyDashDistance(Key.D, firstWidth * 5f);

            Time.fixedDeltaTime = 0.037f;
            collider.size = new Vector2(0.48f, collider.size.y);
            Place(-8f, 1f);
            float secondWidth = collider.bounds.size.x;
            Assert.That(secondWidth, Is.EqualTo(0.6f).Within(0.001f));
            yield return VerifyDashDistance(Key.A, secondWidth * 5f);
        }

        [UnityTest]
        public IEnumerator SolidWallStopsAnInvulnerableDashEarly()
        {
            Place(-14.7f, 0.65f);
            yield return Until(() => player.IsGrounded, "The player did not settle before the barrier.");
            var collider = player.GetComponent<Collider2D>();
            var barrier = GameObject.Find("Starting Barrier").GetComponent<Collider2D>();
            float startX = body.position.x;
            Send(Key.A, Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashInvulnerable, Is.True);
            Assert.That(collider.enabled && !collider.isTrigger, Is.True);
            Send();
            yield return Until(() => !player.IsDashing, "The wall did not stop the dash.");
            Assert.That(collider.bounds.min.x, Is.GreaterThanOrEqualTo(barrier.bounds.max.x - 0.025f));
            Assert.That(startX - body.position.x, Is.InRange(0.5f, 1.2f));
            Assert.That(player.IsDashInvulnerable, Is.False);
            Assert.That(player.GetComponent<DamageReceiver2D>().ApplyDamage(1), Is.EqualTo(DamageResult.Applied));
        }

        [UnityTest]
        public IEnumerator ShorterInvulnerabilityAllowsDamageBeforeDashEnds()
        {
            testSettings = UnityEngine.Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<MovementSettings>("Assets/Movement/DefaultMovement.asset"));
            testSettings.dashInvulnerabilityDuration = 0.05f;
            var playerProperties = new SerializedObject(player);
            playerProperties.FindProperty("settings").objectReferenceValue = testSettings;
            playerProperties.ApplyModifiedPropertiesWithoutUndo();

            var receiver = player.GetComponent<DamageReceiver2D>();
            int initialHealth = receiver.Health;
            Send(Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashInvulnerable, Is.True);
            Assert.That(receiver.ApplyDamage(1), Is.EqualTo(DamageResult.Evaded));
            Assert.That(receiver.Health, Is.EqualTo(initialHealth));

            yield return Until(() => !player.IsDashInvulnerable, "Invulnerability did not expire.");
            Assert.That(player.IsDashing, Is.True);
            Assert.That(receiver.ApplyDamage(1), Is.EqualTo(DamageResult.Applied));
            Assert.That(receiver.Health, Is.EqualTo(initialHealth - 1));
        }

        [UnityTest]
        public IEnumerator TrainingZoneReportsEvadeAndOrdinaryContact()
        {
            Place(-9.3f, 0.65f);
            yield return Until(() => player.IsGrounded, "The player did not settle at the training zone.");
            var receiver = player.GetComponent<DamageReceiver2D>();
            var lastContact = HudText("LastContact");
            DamageResult lastResult = DamageResult.Ignored;
            receiver.DamageResolved += result => lastResult = result;
            Send(Key.J);
            yield return FixedStep;
            Send();
            yield return Until(() => lastResult == DamageResult.Evaded, "The damage trigger did not report an evade.");
            Assert.That(receiver.Health, Is.EqualTo(receiver.MaxHealth));
            Assert.That(lastContact.text, Is.EqualTo("Dano evitado"));
            yield return Until(() => !player.IsDashing, "The training dash did not end.");

            Send(Key.A);
            yield return Until(() => lastResult == DamageResult.Applied, "Ordinary contact did not apply damage.");
            Assert.That(receiver.Health, Is.EqualTo(receiver.MaxHealth - 1));
            Assert.That(lastContact.text, Is.EqualTo("Dano recebido"));
        }

        [UnityTest]
        public IEnumerator RefillingDuringSecondDashDoesNotInterruptIt()
        {
            double startedAt = 0d;
            player.DashStarted += () =>
            {
                if (startedAt == 0d)
                    startedAt = Time.fixedTimeAsDouble;
            };
            Send(Key.J);
            yield return FixedStep;
            Send();
            yield return Until(() => Time.fixedTimeAsDouble >= startedAt + 1.88d,
                "The first cooldown did not approach its deadline.", 110);

            Send(Key.A, Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.DashCharges, Is.Zero);
            Send();
            yield return Until(() => !player.IsDashRecharging, "Charges did not refill during the second dash.", 10);
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.DashCharges, Is.EqualTo(2));
            Assert.That(body.linearVelocity.x, Is.LessThan(-1f));
            yield return Until(() => !player.IsDashing, "The second dash did not finish normally.");
        }

        [UnityTest]
        public IEnumerator HudShowsBothChargesDepletionAndCooldown()
        {
            var count = HudText("ChargeCount");
            var cooldown = HudText("Cooldown");
            var hud = UnityEngine.Object.FindFirstObjectByType<DashTrainingHud>();
            var slots = hud.transform.Find("Panel/ChargeSlots");
            var first = slots.Find("Charge 1").GetComponent<UnityEngine.UI.Image>();
            var second = slots.Find("Charge 2").GetComponent<UnityEngine.UI.Image>();
            Color ready = first.color;
            Assert.That(second.color, Is.EqualTo(ready));
            Assert.That(count.text, Is.EqualTo("2 / 2"));
            Assert.That(cooldown.text, Is.EqualTo("Pronto"));

            Send(Key.J);
            yield return FixedStep;
            Send();
            yield return Until(() => count.text == "1 / 2", "The HUD did not show the first spent charge.");
            Assert.That(second.color, Is.Not.EqualTo(ready));
            Assert.That(first.color, Is.EqualTo(ready));
            Assert.That(cooldown.text, Does.StartWith("Recarga"));
            string initialTime = cooldown.text;
            yield return Until(() => !player.IsDashing, "The first dash did not finish.");
            yield return Steps(12);
            Assert.That(cooldown.text, Is.Not.EqualTo(initialTime).And.StartsWith("Recarga"));

            Send(Key.A, Key.J);
            yield return FixedStep;
            Send();
            yield return Until(() => count.text == "0 / 2", "The HUD did not show empty charges.");
            Assert.That(first.color, Is.EqualTo(second.color).And.Not.EqualTo(ready));
            yield return Until(() => count.text == "2 / 2" && cooldown.text == "Pronto", "The HUD did not show recovery.", 110);
            Assert.That(first.color, Is.EqualTo(ready));
            Assert.That(second.color, Is.EqualTo(ready));
        }

        [UnityTest]
        public IEnumerator JumpAndDashCrossTheCourseGap()
        {
            Place(4.43f, 0.65f);
            yield return Until(() => player.IsGrounded, "Could not reach the takeoff marker.");
            Send(Key.D, Key.Space);
            yield return Steps(4);
            Send(Key.D, Key.Space, Key.J);
            yield return Until(() => body.position.x > 8.35f, "The dash did not clear the course gap.");
            Send();
            yield return Until(() => player.IsGrounded, "The player did not land on the far side.");
            Assert.That(body.position.y, Is.GreaterThan(0.5f));
        }

        [UnityTest]
        public IEnumerator CameraFollowsAndSettlesAtItsOffset()
        {
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.orthographic, Is.True);
            float cameraStart = camera.transform.position.x;

            Send(Key.A);
            yield return Steps(18);
            Assert.That(camera.transform.position.x, Is.LessThan(cameraStart - 0.2f));
            Assert.That(camera.transform.position.x - player.transform.position.x, Is.GreaterThan(2f));
            Send();
            yield return Steps(45);
            Vector3 offset = camera.transform.position - player.transform.position;
            Assert.That(offset.x, Is.EqualTo(1.8f).Within(0.1f));
            Assert.That(offset.y, Is.EqualTo(1.2f).Within(0.1f));
            Assert.That(camera.transform.position.z, Is.EqualTo(-10f));
        }

        [UnityTest]
        public IEnumerator TwoTouchPointersDriveWallJumpAndDashThroughTheActionMap()
        {
            var controls = UnityEngine.Object.FindFirstObjectByType<TouchControls2D>();
            Assert.That(controls, Is.Not.Null);
            var stick = controls.GetComponentInChildren<OnScreenStick>();
            var buttons = controls.GetComponentsInChildren<OnScreenButton>();
            Assert.That(buttons.Length, Is.EqualTo(2));
            var jump = Array.Find(buttons, button => button.controlPath == "<Gamepad>/buttonSouth");
            var dash = Array.Find(buttons, button => button.controlPath == "<Gamepad>/buttonEast");
            var pad = (Gamepad)stick.control.device;
            Assert.That(pad.native, Is.False);
            Assert.That(jump.control.device, Is.SameAs(pad));
            Assert.That(dash.control.device, Is.SameAs(pad));
            touchscreen = InputSystem.AddDevice<Touchscreen>();
            Canvas.ForceUpdateCanvases();
            Vector2 stickCenter = ScreenCenter(stick);
            Vector2 stickLeft = stickCenter + Vector2.left * (stick.movementRange * stick.GetComponentInParent<Canvas>().scaleFactor);
            Vector2 jumpCenter = ScreenCenter(jump);
            Vector2 dashCenter = ScreenCenter(dash);

            Touch(1, InputTouchPhase.Began, stickCenter);
            yield return null;
            yield return null;
            yield return SetUpWallSlide(1);
            yield return Steps(4);
            Send();
            Touch(1, InputTouchPhase.Moved, stickLeft);
            Touch(2, InputTouchPhase.Began, jumpCenter);
            yield return Until(() => body.linearVelocity.x < -8f && body.linearVelocity.y > 8f,
                "The stick and Jump did not produce a directional wall jump together.", 8);
            Assert.That(pad.leftStick.x.ReadValue(), Is.LessThan(-0.7f));
            Assert.That(pad.buttonSouth.isPressed, Is.True);

            Touch(2, InputTouchPhase.Ended, jumpCenter);
            Touch(3, InputTouchPhase.Began, dashCenter);
            yield return Until(() => player.IsDashing && player.DashCharges == 1,
                "The touch Dash did not use a charge.", 8);
            Touch(1, InputTouchPhase.Ended, stickLeft);
            Touch(3, InputTouchPhase.Ended, dashCenter);
            yield return Until(() => Mathf.Abs(pad.leftStick.x.ReadValue()) < 0.01f && !pad.buttonEast.isPressed,
                "The virtual controls did not release.", 8);
        }

        private BoxCollider2D AddTestWall(float x)
        {
            var wall = new GameObject("Simultaneous contact test wall");
            wall.transform.position = new Vector2(x, 2.5f);
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.46f, 5f);
            return collider;
        }

        private static Vector2 ScreenCenter(Component control)
        {
            var rect = (RectTransform)control.transform;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        private void Touch(int id, InputTouchPhase phase, Vector2 position)
        {
            InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = id, phase = phase, position = position });
        }

        private IEnumerator SetUpWallSlide(int wallSide)
        {
            Place(wallSide < 0 ? 16.35f : 18.71f, 2.1f);
            Send(wallSide < 0 ? Key.A : Key.D);
            yield return Until(() => player.IsWallSliding, "The player did not slide down the wall.");
            Assert.That(body.linearVelocity.y, Is.InRange(-2.85f, 0f));
        }

        private static Collider2D CourseWall(int wallSide)
        {
            return GameObject.Find(wallSide < 0 ? "Wall Jump Left" : "Wall Jump Right").GetComponent<Collider2D>();
        }

        private IEnumerator WalkOffDashGap()
        {
            Place(4.82f, 0.65f);
            yield return Steps(5);
            Assert.That(player.IsGrounded, Is.True);
            Send(Key.D);
            yield return Until(() => !player.IsGrounded, "The player did not leave the runway ledge.");
        }

        private IEnumerator CheckRefillDeadline(double startedAt, int remainingCharges)
        {
            float step = Time.fixedDeltaTime;
            yield return Until(() => Time.fixedTimeAsDouble >= startedAt + 2d - 2d * step,
                "The original recharge deadline was not approached.", 110);
            Assert.That(player.DashCharges, Is.EqualTo(remainingCharges));
            Assert.That(player.IsDashRecharging, Is.True);
            yield return Until(() => !player.IsDashRecharging, "The original recharge deadline was missed.", 4);
            Assert.That(Time.fixedTimeAsDouble - startedAt, Is.EqualTo(2d).Within(step + 0.00001d));
            Assert.That(player.DashCharges, Is.EqualTo(2));
            Assert.That(player.DashCooldownRemaining, Is.Zero);
        }

        private IEnumerator VerifyDashDistance(Key direction, float maximum)
        {
            float startX = body.position.x;
            Send(direction, Key.J);
            yield return FixedStep;
            Assert.That(player.IsDashing, Is.True);
            Send();
            yield return Until(() => !player.IsDashing, "The distance-limited dash failed to end.");
            Assert.That(Mathf.Abs(body.position.x - startX), Is.InRange(maximum - 0.001f, maximum + 0.001f));
        }

        private static UnityEngine.UI.Text HudText(string name)
        {
            var hud = UnityEngine.Object.FindFirstObjectByType<DashTrainingHud>();
            return hud.transform.Find("Panel/" + name).GetComponent<UnityEngine.UI.Text>();
        }

        private void Place(float x, float y)
        {
            body.position = new Vector2(x, y);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        private void Send(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        private static IEnumerator Steps(int count)
        {
            for (int step = 0; step < count; step++)
                yield return FixedStep;
        }

        private static IEnumerator Until(Func<bool> condition, string failure, int maxSteps = 90)
        {
            for (int step = 0; step < maxSteps && !condition(); step++)
                yield return FixedStep;

            Assert.That(condition(), Is.True, failure);
        }
    }
}
#endif
