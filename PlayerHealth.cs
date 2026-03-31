using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using FirstGearGames.SmoothCameraShaker;
using TetraCreations.Attributes;

namespace MFPC.PlayerStats
{
    public class PlayerHealth : PlayerStat
    {
        private const float LowHealthPercent = 0.25f;
        private const float VignetteLowHealthIntensity = 0.5f;
        private const float VignetteFadeDuration = 0.3f;
        private const float ColorLerpDuration = 0.5f;
        private const float DeathEffectDelay = 2f;
        private const float EyeCloseDelay = 3f;

        [SerializeField] private bool isDead;
        [SerializeField] private bool isBlock;
        [SerializeField] private bool isInvincible;

        [Title("Health", CustomColor.Bright, CustomColor.Bright, 2f, 20f)]
        public float maxHealth = 100f;
        public float health = 100f;

        [Title("Damage FX", CustomColor.Bright, CustomColor.Bright, 2f, 20f)]
        [SerializeField] private Animation damageScreenAnimation;
        [SerializeField] private Animation healScreenAnimation;
        [SerializeField] private ShakeData damageShake;
        [SerializeField] private Volume volume;
        [SerializeField] private Color healthyColor = Color.green;
        [SerializeField] private Color criticalColor = Color.red;

        [Title("Death", CustomColor.Bright, CustomColor.Bright, 2f, 20f)]
        [SerializeField] private float minForce;
        [SerializeField] private float maxForce;
        [SerializeField] private float timeToWarp;
        [SerializeField] private AudioClip deathSound;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private ParticleSystem deathEffect;

        [Title("Death References", CustomColor.Bright, CustomColor.Bright, 2f, 20f)]
        public Rigidbody deathRigidbody;
        [SerializeField] private CharacterController controller;
        [SerializeField] private Animator mainCameraAnimator;
        [SerializeField] private Collider deathCollider;
        [SerializeField] private Collider damageCollider;
        [SerializeField] private MFPCCameraRotation cameraRotation;
        [SerializeField] private BattleScript battleScript;
        [SerializeField] private Inventory inventory;
        [SerializeField] private EyeClosingScript eyeCloseScript;

        [Title("UI", CustomColor.Bright, CustomColor.Bright, 2f, 20f)]
        [SerializeField] private Animator[] healthScribbles;
        [SerializeField] private Image[] healthScribblesImages;
        [SerializeField] private Image[] eyeLids;

        private Vignette vignette;
        private SoundManager soundManager;
        private Coroutine colorLerpCoroutine;

        public bool IsDead => isDead;
        public bool IsBlock => isBlock;
        public bool IsInvincible => isInvincible;

        protected void Awake()
        {
            MaxStatValue = maxHealth;
            InitializeVignette();
            InitializeScribbles();
        }

        public void SetDamage(float damage)
        {
            if (damage <= 0f || isBlock || isInvincible) return;

            ApplyHealthChange(-damage);
            CameraShakerHandler.Shake(damageShake);
            soundManager.FleshDamage();
        }

        public void SetHeal(float heal)
        {
            if (heal <= 0f) return;

            if (health < maxHealth)
                PlayScreenAnimation(healScreenAnimation);

            ApplyHealthChange(heal);
        }

        public void Death()
        {
            if (isDead) return;

            isDead = true;
            DisablePlayerSystems();
            ApplyDeathPhysics();
            EnableDeathVisuals();
            StartCoroutine(ExecuteDeathSequence());
        }

        private void InitializeVignette()
        {
            if (volume == null || volume.profile == null) return;

            foreach (VolumeComponent component in volume.profile.components)
            {
                if (component is Vignette foundVignette)
                {
                    vignette = foundVignette;
                    break;
                }
            }

            if (vignette == null) return;

            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0f;
        }

        private void InitializeScribbles()
        {
            foreach (Animator scribble in healthScribbles)
            {
                scribble.speed = 1f;
            }
        }

        private void ApplyHealthChange(float delta)
        {
            health = UpdateStatValue(health, delta);
            UpdateStatBar(health);
            UpdateHealthEffects();

            if (health <= 0f)
                Death();
        }

        private void UpdateHealthEffects()
        {
            bool isLowHealth = health <= maxHealth * LowHealthPercent;
            float targetVignetteIntensity = isLowHealth ? VignetteLowHealthIntensity : 0f;

            StartCoroutine(FadeVignette(targetVignetteIntensity));
            soundManager.LowHealth(isLowHealth);
            UpdateHealthColor();
        }

        private void UpdateHealthColor()
        {
            float healthPercent = Mathf.Clamp01(health / maxHealth);
            Color targetColor = Color.Lerp(criticalColor, healthyColor, healthPercent);

            if (colorLerpCoroutine != null)
                StopCoroutine(colorLerpCoroutine);

            colorLerpCoroutine = StartCoroutine(LerpAllScribbleColors(targetColor, ColorLerpDuration));
        }

        private IEnumerator LerpAllScribbleColors(Color targetColor, float duration)
        {
            int count = healthScribblesImages.Length;
            Color[] startColors = new Color[count];

            for (int i = 0; i < count; i++)
                startColors[i] = healthScribblesImages[i].color;

            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                for (int i = 0; i < count; i++)
                    healthScribblesImages[i].color = Color.Lerp(startColors[i], targetColor, t);

                yield return null;
            }

            for (int i = 0; i < count; i++)
                healthScribblesImages[i].color = targetColor;
        }

        private IEnumerator FadeVignette(float targetIntensity)
        {
            if (vignette == null) yield break;

            float startIntensity = vignette.intensity.value;
            float elapsed = 0f;

            while (elapsed < VignetteFadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / VignetteFadeDuration);
                vignette.intensity.value = Mathf.Lerp(startIntensity, targetIntensity, t);
                yield return null;
            }

            vignette.intensity.value = targetIntensity;
        }

        private void DisablePlayerSystems()
        {
            audioSource.clip = null;
            battleScript.enabled = false;
            controller.enabled = false;
            mainCameraAnimator.enabled = false;
            damageCollider.enabled = false;

            if (inventory.CurrentWeaponGO != null)
            {
                Rigidbody weaponRb = inventory.CurrentWeaponGO.GetComponent<Rigidbody>();
                weaponRb.useGravity = true;
                inventory.CurrentWeaponGO.SetActive(false);
            }
        }

        private void ApplyDeathPhysics()
        {
            deathRigidbody.useGravity = true;

            Vector3 randomDirection = UnityEngine.Random.onUnitSphere;
            float randomForce = UnityEngine.Random.Range(minForce, maxForce);
            deathRigidbody.AddForce(randomDirection * randomForce, ForceMode.Impulse);

            deathCollider.enabled = true;
        }

        private void EnableDeathVisuals()
        {
            foreach (Image eyelid in eyeLids)
                eyelid.enabled = true;
        }

        private IEnumerator ExecuteDeathSequence()
        {
            yield return new WaitForSeconds(DeathEffectDelay);

            audioSource.clip = deathSound;
            audioSource.Play();
            deathEffect.Play();

            yield return new WaitForSeconds(EyeCloseDelay);

            eyeCloseScript.EyeClosingActivate();

            yield return new WaitForSeconds(timeToWarp);
        }

        private void PlayScreenAnimation(Animation screenAnimation)
        {
            if (!screenAnimation.isPlaying)
                screenAnimation.Play();
        }
    }
}