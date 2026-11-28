using System.Globalization;
using UnityEngine;

namespace OttMoonrise.Movement
{
    [DisallowMultipleComponent]
    public sealed class DashTrainingHud : MonoBehaviour
    {
        [SerializeField] private PlayerMotor2D motor;
        [SerializeField] private DamageReceiver2D receiver;
        [SerializeField] private UnityEngine.UI.Image chargeTemplate;
        [SerializeField] private UnityEngine.UI.Text chargeCount;
        [SerializeField] private UnityEngine.UI.Text cooldown;
        [SerializeField] private UnityEngine.UI.Text health;
        [SerializeField] private UnityEngine.UI.Text lastContact;
        [SerializeField] private Color readyColor = new Color32(138, 227, 209, 255);
        [SerializeField] private Color spentColor = new Color32(62, 74, 107, 255);
        [SerializeField] private Color rechargeColor = new Color32(255, 208, 140, 255);
        [SerializeField] private Color damageColor = new Color32(255, 170, 157, 255);

        private UnityEngine.UI.Image[] charges;
        private int displayedCharges = -1;
        private int displayedTenths = -1;
        private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("pt-BR");

        public void Bind(PlayerMotor2D playerMotor, DamageReceiver2D playerHealth)
        {
            motor = playerMotor;
            receiver = playerHealth;
        }

        private void OnEnable()
        {
            receiver.DamageResolved += ShowDamageResult;
        }

        private void OnDisable()
        {
            receiver.DamageResolved -= ShowDamageResult;
        }

        private void Start()
        {
            charges = new UnityEngine.UI.Image[motor.MaxDashCharges];
            for (int index = 0; index < charges.Length; index++)
            {
                var slot = Instantiate(chargeTemplate, chargeTemplate.transform.parent);
                slot.name = $"Charge {index + 1}";
                slot.gameObject.SetActive(true);
                charges[index] = slot;
            }

            RefreshDash();
            RefreshHealth();
        }

        private void LateUpdate()
        {
            RefreshDash();
        }

        private void RefreshDash()
        {
            if (displayedCharges != motor.DashCharges)
            {
                displayedCharges = motor.DashCharges;
                chargeCount.text = $"{displayedCharges} / {motor.MaxDashCharges}";
                for (int index = 0; index < charges.Length; index++)
                    charges[index].color = index < displayedCharges ? readyColor : spentColor;
            }

            int tenths = motor.IsDashRecharging ? Mathf.Max(1, Mathf.CeilToInt(motor.DashCooldownRemaining * 10f)) : 0;
            if (displayedTenths == tenths)
                return;

            displayedTenths = tenths;
            cooldown.color = tenths == 0 ? readyColor : rechargeColor;
            cooldown.text = tenths == 0
                ? "Pronto"
                : "Recarga  " + (tenths / 10f).ToString("0.0", DisplayCulture) + " s";
        }

        private void ShowDamageResult(DamageResult result)
        {
            RefreshHealth();
            bool evaded = result == DamageResult.Evaded;
            lastContact.text = evaded ? "Dano evitado" : "Dano recebido";
            lastContact.color = evaded ? readyColor : damageColor;
        }

        private void RefreshHealth()
        {
            health.text = $"Vida  {receiver.Health} / {receiver.MaxHealth}";
        }
    }
}
