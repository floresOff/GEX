using UnityEngine;

namespace Gex
{
    // Persistent screen deflection drives angular velocity, including when the mouse is still.
    public sealed class MouseHelm
    {
        public const float Radius = .21f;
        public float sensitivity = 1f, deadZone = .045f, response = .13f;
        public bool invertY;
        public Vector2 Stick { get; private set; }

        public void Center() => Stick = Vector2.zero;
        public void Place(Vector2 offset,float height)
        {
            if(invertY)offset.y=-offset.y;
            Stick = Vector2.ClampMagnitude(offset / (Radius * Mathf.Max(1,height)),1);
        }
        public void Move(Vector2 delta,float height)
        {
            if(invertY)delta.y=-delta.y;
            Stick = Vector2.ClampMagnitude(Stick+delta*(sensitivity/(Radius*Mathf.Max(1,height))),1);
        }
        public Vector2 Command()
        {
            float amount=Mathf.InverseLerp(deadZone,1,Stick.magnitude);
            return Stick.normalized*(amount*(.38f+.62f*amount));
        }
    }
}
