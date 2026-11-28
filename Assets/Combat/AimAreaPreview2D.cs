using UnityEngine;

namespace OttMoonrise.Combat
{
    internal sealed class AimAreaPreview2D
    {
        private const int CirclePoints = 64;
        private static readonly Color Aiming = new Color32(125, 240, 223, 255);
        private static readonly Color Limited = new Color32(255, 204, 120, 255);
        private static readonly Color Canceling = new Color32(255, 133, 146, 255);
        private static readonly Color BurstAim = new Color32(197, 157, 255, 255);
        private static readonly Color BurstImpact = new Color32(239, 220, 255, 255);
        private readonly LineRenderer range;
        private readonly LineRenderer area;
        private readonly SpriteRenderer marker;
        private AttackSpec drawnSkill;

        public AimAreaPreview2D(Transform owner, Material material, Sprite centerSprite)
        {
            range = MakeLine(owner, "Alcance da mira", 0.035f, material);
            area = MakeLine(owner, "Contorno do alvo", 0.065f, material);
            marker = new GameObject("Centro do alvo").AddComponent<SpriteRenderer>();
            marker.transform.SetParent(owner, false);
            marker.sortingOrder = 29;
            marker.sharedMaterial = material;
            marker.sprite = centerSprite;
            marker.transform.localScale = Vector3.one * (0.40f / centerSprite.bounds.size.x);
            Hide();
        }

        public void ShowAim(Vector2 center, Vector2 target, AttackSpec skill, bool atLimit, bool canceling)
        {
            DrawShape(skill);
            Color color = canceling ? Canceling : atLimit ? Limited : skill.IsTargetedBurst ? BurstAim : Aiming;
            range.transform.position = center;
            SetColor(range, new Color(color.r, color.g, color.b, 0.44f));
            range.enabled = true;
            area.widthMultiplier = 0.065f;
            ShowArea(target, color);
        }

        public void ShowCommitted(Vector2 target, AttackSpec skill, bool impacted)
        {
            DrawShape(skill);
            range.enabled = false;
            area.widthMultiplier = skill.IsTargetedBurst && impacted ? 0.16f : 0.065f;
            if (skill.IsTargetedBurst)
            {
                ShowArea(target, impacted ? BurstImpact : BurstAim);
                return;
            }
            ShowArea(target, impacted ? new Color32(255, 231, 193, 240) : Limited);
        }

        public void Hide()
        {
            range.enabled = area.enabled = marker.enabled = false;
        }

        private void ShowArea(Vector2 target, Color color)
        {
            area.enabled = marker.enabled = true;
            area.transform.position = marker.transform.position = target;
            SetColor(area, color);
            marker.color = color;
        }

        private void DrawShape(AttackSpec skill)
        {
            if (drawnSkill == skill)
                return;
            drawnSkill = skill;
            DrawCircle(range, skill.aimRange);
            if (skill.impactRadius > 0f)
            {
                DrawCircle(area, skill.impactRadius);
                return;
            }

            Vector2 half = skill.size * 0.5f;
            area.positionCount = 4;
            area.SetPosition(0, new Vector3(-half.x, -half.y));
            area.SetPosition(1, new Vector3(half.x, -half.y));
            area.SetPosition(2, new Vector3(half.x, half.y));
            area.SetPosition(3, new Vector3(-half.x, half.y));
        }

        private static void DrawCircle(LineRenderer line, float radius)
        {
            line.positionCount = CirclePoints;
            for (int index = 0; index < CirclePoints; index++)
            {
                float angle = index * (2f * Mathf.PI / CirclePoints);
                line.SetPosition(index, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }

        private static void SetColor(LineRenderer line, Color color) => line.startColor = line.endColor = color;

        private static LineRenderer MakeLine(Transform owner, string name, float width, Material material)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(owner, false);
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.loop = true;
            line.widthMultiplier = width;
            line.numCornerVertices = 2;
            line.sortingOrder = 28;
            return line;
        }
    }
}
