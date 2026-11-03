using UnityEngine;

// Marks a floor as ice. A box that loses its grip on this ice keeps going in a straight line once it
// starts moving, and can't stop or steer until it hits something or reaches ground it can grip.
//   Extras   - pale blue ice: slippery for extras, the player keeps their grip.
//   Player   - rose ice: slippery for the player (and reflections), extras walk on it normally.
//   Everyone - deep glacier ice: slippery for everybody.
public class IceSurface : MonoBehaviour
{
    public enum Kind { Extras, Player, Everyone }

    public Kind slipperyFor = Kind.Extras;

    public bool IsSlipperyFor(bool isExtra)
    {
        return slipperyFor == Kind.Everyone || (slipperyFor == Kind.Extras) == isExtra;
    }
}
