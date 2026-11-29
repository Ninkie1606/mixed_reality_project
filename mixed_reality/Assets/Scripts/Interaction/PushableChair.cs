using UnityEngine;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Stoel die je kunt pakken of wegduwen. Slaapt bij het starten, zodat stoelen die strak onder een tafel staan
    /// niet door fysica-overlap wegschieten, en gebruikt extra demping zodat hij niet blijft glijden.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PushableChair : MonoBehaviour
    {
        void Awake()
        {
            var body = GetComponent<Rigidbody>();
            body.linearDamping = 1.5f;
            body.angularDamping = 4f;
            body.Sleep();
        }
    }
}
