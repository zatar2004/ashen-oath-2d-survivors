using AshenOath.Data;
using AshenOath.Utilities;
using UnityEngine;

namespace AshenOath.Loot
{
    public enum PickupKind { Experience, Coin, Consumable }

    public enum PickupState
    {
        /// <summary>Bouncing out of an enemy or chest.</summary>
        Popping,
        /// <summary>Resting on the ground (gentle bob).</summary>
        Idle,
        /// <summary>Flying to the player; collected on reach.</summary>
        Attracted,
    }

    /// <summary>
    /// Simulation state of one pooled pickup. <see cref="Position"/> is the ground point (used for
    /// ranges); <see cref="Height"/> is a purely visual lift (pop-out bounce).
    /// </summary>
    public sealed class Pickup : IPoolable
    {
        public bool InUse { get; set; }
        public int Generation { get; set; }

        public PickupKind Kind;
        public int Value;
        public ConsumableDefinition Consumable;
        public PickupState State;
        public Vector2 Position;
        public float Height;
        public float Age;

        /// <summary>Attracted by a magnet regardless of range (applied once the pop-out finishes).</summary>
        public bool Magnetized;
        /// <summary>Consumables only: inventory space is reserved for this item while it flies.</summary>
        public bool Reserved;

        internal Vector2 PopFrom, PopTo;
        internal float PopTime, PopDuration, PopHeight;
        internal float Speed;
        internal float BobPhase;
        internal PickupView View;

        /// <summary>Gems and coins answer magnets; consumables never do.</summary>
        public bool IsMagnetic => Kind != PickupKind.Consumable;

        internal void Reset()
        {
            Kind = PickupKind.Experience;
            Value = 0;
            Consumable = null;
            State = PickupState.Idle;
            Position = Vector2.zero;
            Height = 0f;
            Age = 0f;
            Magnetized = false;
            Reserved = false;
            PopFrom = PopTo = Vector2.zero;
            PopTime = PopDuration = PopHeight = 0f;
            Speed = 0f;
            BobPhase = 0f;
        }
    }

    /// <summary>Scene objects of one pickup: the sprite and its ground shadow.</summary>
    internal sealed class PickupView
    {
        public readonly GameObject Root;
        public readonly Transform Transform;
        public readonly SpriteRenderer Renderer;
        public readonly Transform ShadowTransform;
        public readonly SpriteRenderer Shadow;
        public float BaseScale = 1f;
        public float ShadowScale = 0.3f;

        public PickupView(Transform parent, ArtCatalog art)
        {
            Root = new GameObject("Pickup");
            Root.transform.SetParent(parent, false);
            Transform = Root.transform;
            Renderer = Root.AddComponent<SpriteRenderer>();
            Renderer.sortingLayerName = Enemies.SortingLayers.Pickups;
            if (art != null && art.spriteMaterial != null) Renderer.sharedMaterial = art.spriteMaterial;

            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(parent, false);
            ShadowTransform = shadowGo.transform;
            Shadow = shadowGo.AddComponent<SpriteRenderer>();
            Shadow.sortingLayerName = Enemies.SortingLayers.Shadow;
            Shadow.sprite = art != null ? art.shadow : null;
            if (art != null && art.spriteMaterial != null) Shadow.sharedMaterial = art.spriteMaterial;
        }

        public void SetVisible(bool visible)
        {
            if (Root.activeSelf != visible) Root.SetActive(visible);
            var s = ShadowTransform.gameObject;
            if (s.activeSelf != visible) s.SetActive(visible);
        }
    }
}
