using UnityEngine;

namespace VRSchool.Visual
{
    /// <summary>
    /// Houdt de bewegende onderdelen (deuren, deksels, grijpbare props) van een gespiegelde kamerkopie gelijk aan de echte kamer.
    /// De kopie heeft dezelfde hiërarchie als de bron: de ouder van elk doel is de kopie van de oorspronkelijke ouder van de bron.
    /// De pose van de bron t.o.v. die oorspronkelijke ouder is dus de lokale pose van het doel, ook onder een negatieve schaal
    /// en ook als XRI de bron bij het grijpen loskoppelt (SetParent(null)). Geen allocaties per frame.
    /// </summary>
    public class MirrorCopySync : MonoBehaviour
    {
        [SerializeField] Transform[] sources;
        [SerializeField] Transform[] targets;

        Transform[] sourceParents;

        void Awake()
        {
            var count = sources == null || targets == null ? 0 : Mathf.Min(sources.Length, targets.Length);
            sourceParents = new Transform[count];
            for (var i = 0; i < count; i++)
                sourceParents[i] = sources[i] != null ? sources[i].parent : null;
        }

        void LateUpdate()
        {
            for (var i = 0; i < sourceParents.Length; i++)
            {
                var source = sources[i];
                var target = targets[i];
                var parent = sourceParents[i];
                if (source == null || target == null || parent == null)
                    continue;
                target.SetLocalPositionAndRotation(parent.InverseTransformPoint(source.position),
                    Quaternion.Inverse(parent.rotation) * source.rotation);
            }
        }
    }
}
