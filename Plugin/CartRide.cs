using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Is this riding in a cart? The game's own answer (inCart) is only yes while it touches the cart's inside and is moving:
    /// sat on top of the pile, hanging over the side or gone still, it can drop out, and something that walks by itself set off
    /// again. This also says yes to anything whose middle is over the cart. Works on every game, not just the host's.
    /// </summary>
    internal class CartRide
    {
        const float Side = 0.25f, Above = 1f;       // metres over its side, and above the top of its inside
        static PhysGrabCart[] carts = new PhysGrabCart[0];
        static float lookAgain;
        float next; bool over;

        internal bool On(PhysGrabObject grab)
        {
            if (!grab) return false;
            if (grab.impactDetector && grab.impactDetector.inCart) return true;
            if (Time.time >= next) { next = Time.time + 0.1f; over = Over(grab.centerPoint); }
            return over;
        }

        static bool Over(Vector3 at)
        {
            if (Time.time >= lookAgain || Time.time < lookAgain - 2f)
            {
                lookAgain = Time.time + 2f;
                carts = Object.FindObjectsByType<PhysGrabCart>(FindObjectsSortMode.None);
            }
            foreach (var cart in carts)
            {
                if (!cart || !cart.inCart) continue;
                var inside = cart.inCart.GetComponent<BoxCollider>();
                if (!inside || !inside.enabled || !inside.gameObject.activeInHierarchy) continue;
                // Straight down from its middle: does that meet the inside? It may hang over the side a little, but only up at
                // the rim's height: something on the floor next to the cart isn't in it.
                for (float down = 0f; down <= Above; down += 0.2f)
                {
                    Vector3 p = at + Vector3.down * down, off = inside.ClosestPoint(p) - p;
                    if (off.sqrMagnitude < 1e-4f) return true;
                    if (p.y > inside.bounds.center.y && off.sqrMagnitude < Side * Side) return true;
                }
            }
            return false;
        }
    }
}
