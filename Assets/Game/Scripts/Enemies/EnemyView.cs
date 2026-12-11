using System.Collections.Generic;
using AshenOath.Animation;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Enemies
{
    /// <summary>Scene representation of one enemy: rig, shadow, hit flash, death fade. Pooled per rig.</summary>
    public sealed class EnemyView : MonoBehaviour
    {
        public RigView Rig { get; private set; }
        public RigDefinition RigDefinition { get; private set; }
        public float VisualScale { get; private set; }

        readonly HumanoidAnimator _animator = new HumanoidAnimator();
        SpriteRenderer _shadow;
        EnemyUnit _unit;
        float _baseShadowScale = 1f;

        public void Build(RigDefinition rig, ArtCatalog art, float visualScale, float strideScale, float referenceSpeed)
        {
            RigDefinition = rig;
            VisualScale = visualScale;
            var body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            Rig = body.AddComponent<RigView>();
            Rig.Build(rig, art.spriteMaterial, art.flashMaterial, SortingLayers.Actors, visualScale);

            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(transform, false);
            _shadow = shadowGo.AddComponent<SpriteRenderer>();
            _shadow.sprite = art.shadow;
            _shadow.sortingLayerName = SortingLayers.Shadow;
            if (art.spriteMaterial != null) _shadow.sharedMaterial = art.spriteMaterial;
            float footSpan = rig != null ? Mathf.Max(0.5f, rig.canvasSize.x / rig.pixelsPerUnit * 0.42f) : 0.8f;
            _baseShadowScale = footSpan * visualScale;
            shadowGo.transform.localScale = Vector3.one * _baseShadowScale;

            _animator.StrideScale = strideScale;
            _animator.ReferenceSpeed = Mathf.Max(0.5f, referenceSpeed);
        }

        public void Bind(EnemyUnit unit)
        {
            _unit = unit;
            gameObject.SetActive(true);
            Rig.ResetPose();
            _animator.Reset();
            _shadow.color = Color.white;
            transform.position = new Vector3(unit.Position.x, unit.Position.y, 0f);
        }

        public void SetAttackStyle(AttackStyle style) => _animator.Style = style;

        public void Sync(float frameDelta)
        {
            if (_unit == null) return;
            transform.position = new Vector3(_unit.Position.x, _unit.Position.y, 0f);
            Rig.SetFacing(_unit.FacingSign);
            Rig.SetFlash(_unit.FlashTimer > 0f);

            float attack = _unit.AttackAnimTimer > 0f && _unit.AttackAnimDuration > 0f
                ? 1f - _unit.AttackAnimTimer / _unit.AttackAnimDuration : -1f;
            float hit = _unit.HitReactTimer > 0f ? _unit.HitReactTimer / 0.18f : 0f;
            float death = -1f;
            if (_unit.Dying)
            {
                float total = _unit.IsBoss ? EnemySystem.BossDeathDuration : EnemySystem.DeathDuration;
                death = 1f - Mathf.Clamp01(_unit.DeathTimer / total);
                float fade = Mathf.Clamp01((1f - death) / 0.4f);
                Rig.SetColor(new Color(1f, 1f, 1f, fade));
                _shadow.color = new Color(1f, 1f, 1f, fade);
            }
            float dt = Time.timeScale > 0f ? frameDelta : 0f;
            _animator.Apply(Rig, dt, _unit.MoveVelocity.magnitude, attack, hit, death);
        }

        public void Unbind()
        {
            _unit = null;
            gameObject.SetActive(false);
        }
    }

    /// <summary>Creates and recycles enemy views, one pool per rig so parts are never rebuilt on respawn.</summary>
    public sealed class EnemyViewFactory
    {
        readonly Transform _parent;
        readonly ArtCatalog _art;
        readonly Dictionary<(RigDefinition, float), Stack<EnemyView>> _free = new Dictionary<(RigDefinition, float), Stack<EnemyView>>();
        readonly List<EnemyView> _all = new List<EnemyView>();

        public int Created => _all.Count;

        public EnemyViewFactory(Transform parent, ArtCatalog art)
        {
            _parent = parent;
            _art = art;
        }

        public EnemyView Acquire(RigDefinition rig, float visualScale, float strideScale, float referenceSpeed)
        {
            var key = (rig, visualScale);
            if (_free.TryGetValue(key, out var stack) && stack.Count > 0) return stack.Pop();
            var go = new GameObject(rig != null ? $"Enemy_{rig.assetId}" : "Enemy");
            go.transform.SetParent(_parent, false);
            var view = go.AddComponent<EnemyView>();
            view.Build(rig, _art, visualScale, strideScale, referenceSpeed);
            _all.Add(view);
            return view;
        }

        public void Release(EnemyView view)
        {
            view.Unbind();
            var key = (view.RigDefinition, view.VisualScale);
            if (!_free.TryGetValue(key, out var stack)) _free[key] = stack = new Stack<EnemyView>();
            stack.Push(view);
        }

        public void DestroyAll()
        {
            foreach (var v in _all) if (v != null) Object.Destroy(v.gameObject);
            _all.Clear();
            _free.Clear();
        }
    }

    public static class SortingLayers
    {
        public const string Ground = "Ground";
        public const string GroundDecor = "GroundDecor";
        public const string GroundFX = "GroundFX";
        public const string Telegraph = "Telegraph";
        public const string Shadow = "Shadow";
        public const string Pickups = "Pickups";
        public const string Actors = "Actors";
        public const string AirFX = "AirFX";
        public const string Overhead = "Overhead";
    }
}
