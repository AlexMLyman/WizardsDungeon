// Marker for any behaviour that continuously bobs a weapon's local transform (UIWeaponBob,
// PickupBob, or anything else added later). Weapon.SlideOutRoutine/SlideInRoutine look this up
// and toggle its enabled state so a bob script can't fight the slide tween for control of the
// same localPosition - without Weapon needing to know or care which concrete bob script it is.
// No members to implement: Behaviour.enabled already satisfies this, so a bob script only needs
// to add ": IWeaponBob" to its class declaration.
public interface IWeaponBob
{
    bool enabled { get; set; }
}
