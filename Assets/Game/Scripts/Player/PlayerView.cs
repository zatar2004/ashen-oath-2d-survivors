using AshenOath.Animation;
using AshenOath.Data;
using AshenOath.Enemies;
using UnityEngine;

namespace AshenOath.Player
{
    /// <summary>Scene representation of the hero: rig, shadow, facing, hit flash, direction marker.</summary>
    public sealed class PlayerView : MonoBehaviour
    {
        readonly HumanoidAnimator _animator = new HumanoidAnimator();
        RigView _rig;
        SpriteRenderer _shadow;
        SpriteRenderer _arrow;
        PlayerUnit _unit;
        float _deathTime = -1f;
        float _flash;

        public RigView Rig => _rig;

        public void Build(HeroDefinition hero, ArtCatalog art, float referenceSpeed)
        {
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(transform, false);
            _shadow = shadowGo.AddComponent<SpriteRenderer>();
            _shadow.sprite = art.shadow;
            _shadow.sortingLayerName = SortingLayers.Shadow;
            if (art.spriteMaterial != null) _shadow.sharedMaterial = art.spriteMaterial;
            shadowGo.transform.localScale = Vector3.one * (0.9f * hero.visualScale);

            if (art.directionArrow != null)
            {
                var arrowGo = new GameObject("Direction");
                arrowGo.transform.SetParent(transform, false);
                _arrow = arrowGo.AddComponent<SpriteRenderer>();
                _arrow.sprite = art.directionArrow;
                _arrow.sortingLayerName = SortingLayers.Telegraph;
                if (art.spriteMaterial != null) _arrow.sharedMaterial = art.spriteMaterial;
                _arrow.color = new Color(1f, 1f, 1f, 0.55f);
            }

            var body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            _rig = body.AddComponent<RigView>();
            _rig.Build(hero.rig, art.spriteMaterial, art.flashMaterial, SortingLayers.Actors, hero.visualScale);
            _animator.StrideScale = hero.strideScale;
            _animator.ReferenceSpeed = referenceSpeed;
            _animator.Style = AttackStyle.Thrust;
            _animator.Reset();
        }

        public void Bind(PlayerUnit unit)
        {
            _unit = unit;
            _deathTime = -1f;
            _rig.ResetPose();
            transform.position = unit.Position;
        }

        public void SetAttackStyle(AttackStyle style) => _animator.Style = style;

        public void Sync(float frameDelta)
        {
            if (_unit == null) return;
            float dt = Time.timeScale > 0f ? frameDelta : 0f;
            transform.position = new Vector3(_unit.Position.x, _unit.Position.y, 0f);
            _rig.SetFacing(_unit.FacingSign);

            // Flash once per hit, then blink softly during the grace period.
            if (_unit.HitReactTimer > 0.13f) _flash = 0.07f;
            _flash -= dt;
            _rig.SetFlash(_flash > 0f && !AshenOath.Core.TrailerRecorder.HideHeroFlash);
            float blink = _unit.GraceTimer > 0f && _unit.Alive ? 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 30f)) : 1f;

            float death = -1f;
            if (!_unit.Alive)
            {
                if (_deathTime < 0f) _deathTime = 0f;
                _deathTime += dt;
                death = Mathf.Clamp01(_deathTime / 1.1f);
            }
            _rig.SetColor(new Color(1f, 1f, 1f, death >= 0f ? 1f - Mathf.Clamp01((death - 0.6f) / 0.4f) * 0.5f : blink));

            float attack = _unit.AttackAnimTimer > 0f && _unit.AttackAnimDuration > 0f
                ? 1f - _unit.AttackAnimTimer / _unit.AttackAnimDuration : -1f;
            float hit = _unit.HitReactTimer > 0f ? _unit.HitReactTimer / 0.2f : 0f;
            _animator.Apply(_rig, dt, _unit.Velocity.magnitude, attack, hit, death);

            if (_arrow != null)
            {
                bool show = _unit.Alive && _unit.MoveInput.sqrMagnitude > 0.01f;
                _arrow.enabled = show;
                if (show)
                {
                    Vector2 d = _unit.MoveInput.normalized;
                    _arrow.transform.localPosition = new Vector3(d.x * 0.75f, d.y * 0.42f + 0.05f, 0f);
                    _arrow.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                }
            }
        }
    }
}
