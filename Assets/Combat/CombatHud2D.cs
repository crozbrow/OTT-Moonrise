using System.Globalization;
using OttMoonrise.Movement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace OttMoonrise.Combat
{
    public sealed class CombatHud2D : MonoBehaviour
    {
        [SerializeField] private PlayerCombat2D combat;
        [SerializeField] private DamageReceiver2D player;
        [SerializeField] private DamageReceiver2D[] enemies;
        [SerializeField] private Text[] enemyLabels;
        [SerializeField] private Text[] skillLabels;
        [SerializeField] private Text[] touchSkillLabels;
        [SerializeField] private Text basicLabel;
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private Text classLabel;
        [SerializeField] private Image chargeFill;

        private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("pt-BR");
        private static readonly string[] SkillKeys = { "Q  ", "E  ", "R  " };
        private static readonly string[] TouchNames = { "Corte", "Dança", "Eclipse" };
        private static readonly Color Ready = new Color32(168, 233, 217, 255);
        private static readonly Color Recovering = new Color32(255, 199, 151, 255);
        private readonly int[] shownCooldown = { -1, -1, -1 };
        private int[] shownHealth;
        private Image[] touchFrames;
        private string attackCaption;
        private string feedbackCaption;
        private Color feedbackColor;
        private float feedbackEndsAt;
        private int attackHits;
        private Rect lastSafeArea;
        private Vector2Int lastSize;
        private ScreenOrientation previousOrientation;
        private CharacterClass characterClass;
        private string idleCaption;
        private string defeatedCaption;
        private AreaAim2D aim;
        private Image cancelZone;
        private Text cancelLabel;

        public void Bind(PlayerCombat2D controller, DamageReceiver2D health, CharacterClass identity)
        {
            combat = controller;
            player = health;
            characterClass = identity;
        }

        private void Awake()
        {
            if (Application.isMobilePlatform)
            {
                previousOrientation = Screen.orientation;
                Screen.orientation = previousOrientation == ScreenOrientation.LandscapeRight
                    ? ScreenOrientation.LandscapeRight : ScreenOrientation.LandscapeLeft;
            }

            shownHealth = new int[enemies.Length];
            for (int index = 0; index < shownHealth.Length; index++)
                shownHealth[index] = -1;
            touchFrames = new Image[touchSkillLabels.Length];
            for (int index = 0; index < touchFrames.Length; index++)
                touchFrames[index] = touchSkillLabels[index].transform.parent.GetComponent<Image>();

            string className = characterClass != null ? characterClass.displayName : "Assassino";
            defeatedCaption = className + " derrotado";
            idleCaption = combat.Profile.UsesDirectionalBasic ? "Segure para mirar"
                : "Ataque básico  ·  Mouse esquerdo";
            if (chargeFill != null)
                chargeFill.transform.parent.gameObject.SetActive(false);
            if (classLabel != null)
            {
                classLabel.text = className;
                classLabel.color = characterClass.accent;
            }

            aim = combat.Aim;
            if (aim != null)
                SetUpDragButtons();
            if (combat.BasicAim != null)
                SetUpBasicAimButton();
        }

        private void OnEnable()
        {
            combat.AttackStarted += OnAttackStarted;
            combat.HitsLanded += OnHitsLanded;
            combat.SkillOnCooldown += OnSkillOnCooldown;
            if (aim != null)
                aim.Ended += OnAimEnded;
        }

        private void OnDisable()
        {
            combat.AttackStarted -= OnAttackStarted;
            combat.HitsLanded -= OnHitsLanded;
            combat.SkillOnCooldown -= OnSkillOnCooldown;
            if (aim != null)
                aim.Ended -= OnAimEnded;
        }

        private void OnDestroy()
        {
            if (Application.isMobilePlatform)
                Screen.orientation = previousOrientation;
        }

        private void LateUpdate()
        {
            RefreshSafeArea();
            RefreshCancelZone();
            for (int index = 0; index < skillLabels.Length; index++)
            {
                int tenths = Mathf.CeilToInt(combat.CooldownRemaining((CombatCommand)(index + 1)) * 10f);
                if (tenths == shownCooldown[index])
                    continue;

                shownCooldown[index] = tenths;
                string time = tenths == 0 ? string.Empty : (tenths / 10f).ToString("0.0", DisplayCulture) + " s";
                var skill = combat.Profile.GetSkill((CombatCommand)(index + 1));
                string touchName = string.IsNullOrEmpty(skill.touchTitle) ? TouchNames[index] : skill.touchTitle;
                skillLabels[index].text = SkillKeys[index] + skill.title + (tenths == 0 ? "   Pronto" : "   " + time);
                skillLabels[index].color = tenths == 0 ? Ready : Recovering;
                touchSkillLabels[index].text = tenths == 0 ? touchName : touchName + "\n" + time;
                touchSkillLabels[index].color = tenths == 0 ? Ready : Recovering;
                if (touchFrames[index] != null)
                    touchFrames[index].color = tenths == 0 ? Ready : new Color32(150, 113, 102, 255);
            }

            for (int index = 0; index < enemies.Length; index++)
            {
                var enemy = enemies[index];
                int health = enemy != null ? enemy.Health : 0;
                if (health == shownHealth[index])
                    continue;

                shownHealth[index] = health;
                enemyLabels[index].text = health == 0
                    ? $"Alvo {index + 1}  Derrotado" : $"Alvo {index + 1}  {health} / {enemy.MaxHealth}";
            }

            if (!player.IsAlive)
                ShowStatus(defeatedCaption, Recovering);
            else if (aim != null && aim.IsAiming)
                ShowAimStatus();
            else if (combat.BasicAim != null && combat.BasicAim.IsAiming)
                ShowStatus("Solte para disparar", Ready);
            else if (Time.time < feedbackEndsAt)
                ShowStatus(feedbackCaption, feedbackColor);
            else if (combat.CurrentAttack != null)
                ShowStatus(attackCaption, Ready);
            else
                ShowStatus(idleCaption, Color.white);
        }

        private void OnAttackStarted(CombatCommand command, int comboStep)
        {
            attackHits = 0;
            var attack = combat.CurrentAttack;
            attackCaption = attack.IsTargeted ? $"{attack.title} · Lançado"
                : command == CombatCommand.Basic && !combat.Profile.UsesDirectionalBasic
                    ? $"{comboStep}/{combat.Profile.basicCombo.Length}  ·  {attack.title}" : attack.title;
            SetFeedback(attackCaption, Ready, Mathf.Max(.38f, attack.Duration));
        }

        private void OnHitsLanded(int hits)
        {
            attackHits += hits;
            SetFeedback(attackHits == 1 ? "Acerto!" : $"Acertos  ×{attackHits}", new Color32(255, 232, 140, 255), .42f);
        }

        private void OnSkillOnCooldown(CombatCommand command)
        {
            SetFeedback($"{combat.Profile.GetSkill(command).title} em recarga", Recovering, .48f);
        }

        private void SetUpDragButtons()
        {
            cancelZone = new GameObject("Área de cancelar mira", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            RectTransform zone = cancelZone.rectTransform;
            zone.SetParent(safeArea, false);
            zone.anchorMin = zone.anchorMax = new Vector2(0.5f, 0f);
            zone.anchoredPosition = new Vector2(0f, 48f);
            zone.sizeDelta = new Vector2(230f, 58f);
            cancelZone.raycastTarget = false;

            cancelLabel = new GameObject("Rótulo de cancelar", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            cancelLabel.rectTransform.SetParent(zone, false);
            cancelLabel.rectTransform.anchorMin = Vector2.zero;
            cancelLabel.rectTransform.anchorMax = Vector2.one;
            cancelLabel.rectTransform.offsetMin = cancelLabel.rectTransform.offsetMax = Vector2.zero;
            cancelLabel.font = basicLabel.font;
            cancelLabel.fontSize = 18;
            cancelLabel.fontStyle = FontStyle.Bold;
            cancelLabel.alignment = TextAnchor.MiddleCenter;
            cancelLabel.color = new Color32(255, 230, 232, 255);
            cancelLabel.raycastTarget = false;
            cancelZone.gameObject.SetActive(false);

            for (int index = 0; index < touchFrames.Length; index++)
            {
                CombatCommand slot = (CombatCommand)(index + 1);
                if (!combat.Profile.GetSkill(slot).IsTargeted || touchFrames[index] == null)
                    continue;
                var button = touchFrames[index].gameObject;
                if (button.TryGetComponent(out OnScreenButton onScreen))
                    onScreen.enabled = false;
                button.AddComponent<DragAimButton>().Bind(aim, slot, zone);
            }
        }

        private void SetUpBasicAimButton()
        {
            if (touchSkillLabels.Length == 0)
                return;

            var controls = touchSkillLabels[0].GetComponentInParent<TouchControls2D>(true);
            if (controls == null)
                return;

            foreach (var button in controls.GetComponentsInChildren<OnScreenButton>(true))
            {
                if (button.controlPath != "<Gamepad>/buttonWest")
                    continue;

                button.enabled = false;
                button.gameObject.AddComponent<BasicAimButton>().Bind(combat.BasicAim);
                break;
            }
        }

        private void RefreshCancelZone()
        {
            if (cancelZone == null)
                return;
            cancelZone.gameObject.SetActive(aim.IsDragging);
            if (!aim.IsDragging)
                return;
            cancelZone.color = aim.OverCancelZone ? new Color32(158, 45, 70, 255) : new Color32(74, 38, 63, 246);
            cancelLabel.text = aim.OverCancelZone ? "Solte para cancelar" : "Arraste aqui para cancelar";
        }

        private void ShowAimStatus()
        {
            if (aim.OverCancelZone)
                ShowStatus("Solte para cancelar", Recovering);
            else if (aim.AtMaximumRange)
                ShowStatus("Alcance máximo · Solte para lançar", Recovering);
            else
                ShowStatus(aim.IsDragging ? "Arraste a mira · Solte para lançar" : "Mire com o mouse · Esc cancela", Ready);
        }

        private void OnAimEnded(AreaAim2D.Outcome outcome)
        {
            switch (outcome)
            {
                case AreaAim2D.Outcome.Confirmed: SetFeedback("Alvo confirmado", Ready, .40f); break;
                case AreaAim2D.Outcome.Canceled: SetFeedback("Mira cancelada", Recovering, .65f); break;
                case AreaAim2D.Outcome.Unavailable: SetFeedback("Habilidade indisponível", Recovering, .65f); break;
            }
        }

        private void SetFeedback(string caption, Color color, float duration)
        {
            feedbackCaption = caption;
            feedbackColor = color;
            feedbackEndsAt = Time.time + duration;
        }

        private void ShowStatus(string caption, Color color)
        {
            if (basicLabel.text != caption)
                basicLabel.text = caption;
            if (basicLabel.color != color)
                basicLabel.color = color;
        }

        private void RefreshSafeArea()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            Rect area = Screen.safeArea;
            if (size.x <= 0 || size.y <= 0 || area.width <= 0f || area.height <= 0f
                || (size == lastSize && area == lastSafeArea))
                return;

            lastSize = size;
            lastSafeArea = area;
            safeArea.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
            safeArea.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }
    }
}
