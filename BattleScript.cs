using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public enum WeaponType { none, sword, axe, spear }
[Serializable] public enum AttackType { Primary, Secondary }

[Serializable]
public struct WeaponComboData
{
    public WeaponType type;
    public List<string> comboAttackAnimations;
    public string secondaryAttackAnimation;
}

public class BattleScript : MonoBehaviour
{
    [SerializeField] private Inventory inventory;
    [SerializeField] private Animator weaponAnimator;
    [SerializeField] private WeaponHandler weaponHandler;
    [SerializeField] private Collider parryCollider;
    [SerializeField] private WeaponType currentWeapon = WeaponType.none;
    [SerializeField] private List<WeaponComboData> allWeaponCombos;
    [SerializeField] private float damageBonus;

    private bool isCombo1;
    private bool isCombo2;
    private bool isParry;
    private bool isParrying;
    private Dictionary<WeaponType, WeaponComboData> weaponDataLookup;
    private Dictionary<WeaponType, GameObject> weaponObjectsLookup;

    private void Awake()
    {
        weaponDataLookup = new Dictionary<WeaponType, WeaponComboData>();
        foreach (var data in allWeaponCombos)
        {
            if (!weaponDataLookup.ContainsKey(data.type))
            {
                weaponDataLookup.Add(data.type, data);
            }
        }
    }

    public void PerformComboAttack(WeaponType weapon, int comboLevel)
    {
        if (!weaponDataLookup.TryGetValue(weapon, out WeaponComboData data))
        {
            return;
        }

        int animationIndex = comboLevel - 1;
        if (animationIndex < 0 || animationIndex >= data.comboAttackAnimations.Count)
        {
            return;
        }

        string animationToPlay = data.comboAttackAnimations[animationIndex];

        if (!string.IsNullOrEmpty(animationToPlay))
        {
            weaponAnimator.SetTrigger(animationToPlay);
            weaponHandler.AttackFalse();
        }
        else
        {
        }
    }

    public void PerformSecondaryAttack(WeaponType weapon, bool startAttack)
    {
        if (isParry) return;

        if (!weaponDataLookup.TryGetValue(weapon, out WeaponComboData data))
        {
            return;
        }

        string animationName = data.secondaryAttackAnimation;
        if (string.IsNullOrEmpty(animationName))
        {
            return;
        }

        if (weapon == WeaponType.axe)
        {
            weaponAnimator.SetBool(animationName, startAttack);
        }
        else
        {
            if (startAttack)
            {
                weaponAnimator.SetTrigger(animationName);
                weaponHandler.AttackFalse();
            }
        }
    }

    private void InitializeWeaponDictionaries()
    {
        weaponDataLookup = new Dictionary<WeaponType, WeaponComboData>();
        weaponObjectsLookup = new Dictionary<WeaponType, GameObject>();

        foreach (var data in allWeaponCombos)
        {
            if (!weaponDataLookup.ContainsKey(data.type))
            {
                weaponDataLookup.Add(data.type, data);
            }
        }

        for (int i = 0; i < inventory.weapons.Count; i++)
        {
            WeaponType type = (WeaponType)(i + 1);
            if (!weaponObjectsLookup.ContainsKey(type) && inventory.weapons[i] != null)
            {
                weaponObjectsLookup.Add(type, inventory.weapons[i]);
                inventory.weapons[i].SetActive(false);
            }
        }
    }

    public void SetWeapon(WeaponType newWeapon)
    {
        if (currentWeapon == newWeapon) return;

        if (weaponObjectsLookup.TryGetValue(currentWeapon, out GameObject currentObj))
        {
            currentObj.SetActive(false);
        }

        if (weaponDataLookup.ContainsKey(newWeapon))
        {
            currentWeapon = newWeapon;
            isCombo1 = false;
            isCombo2 = false;

            if (weaponObjectsLookup.TryGetValue(newWeapon, out GameObject newObj))
            {
                newObj.SetActive(true);
            }

            weaponAnimator.SetInteger("WeaponType", (int)newWeapon);
        }
    }

    public void Parry(bool value)
    {
        isParrying = value;
        weaponAnimator.SetBool(currentWeapon + "_parry", value);
        parryCollider.enabled = value;
    }

    public WeaponType GetCurrentWeapon()
    {
        return currentWeapon;
    }

    public bool IsWeaponEquipped(WeaponType type)
    {
        return currentWeapon == type;
    }

    #region Getters
    public bool IsParrying() => isParrying;
    public bool isInCombo() => isCombo1 || isCombo2;
    public bool IsParry() => isParry;

    public Collider ParryCollider
    {
        get { return parryCollider; }
        set { parryCollider = value; }
    }
    #endregion
}