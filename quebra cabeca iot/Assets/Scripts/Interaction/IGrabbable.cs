using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Something the user can point at, pick up and drop: a component or a cable plug.
    /// <see cref="ObjectGrabber"/> drives it from the pointer and knows nothing else about it.
    /// </summary>
    public interface IGrabbable
    {
        /// <summary>False for fixed objects such as the traffic light. They are ignored by the pointer.</summary>
        bool CanGrab { get; }

        /// <summary>Name in Portuguese, shown to the user.</summary>
        string DisplayName { get; }

        void SetHover(bool hovering);

        /// <summary>The user pressed the button over this object.</summary>
        void BeginCarry(Ray ray);

        /// <summary>Called every frame while the button is held.</summary>
        void UpdateCarry(Ray ray);

        /// <summary>Turns the carried object around the vertical axis.</summary>
        void Rotate(float degrees);

        /// <summary>The user released the button.</summary>
        void EndCarry();
    }
}
