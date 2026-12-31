using System.Collections;
using UnityEngine;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Drankautomaat: een druk op de keuzeknop (ButtonFx.Pressed) klapt de uitgifteklep open en laat een product
    /// in de bak vallen. Maximaal 'maxAlive' producten tegelijk, zodat er geen berg flesjes ontstaat.
    /// </summary>
    [RequireComponent(typeof(ButtonFx))]
    public class VendingDispenser : MonoBehaviour
    {
        [SerializeField] GameObject productPrefab;
        [SerializeField] Transform spawnPoint;
        [SerializeField] HingeLid flap;
        [SerializeField] int maxAlive = 4;

        readonly System.Collections.Generic.List<GameObject> spawned = new();

        /// <summary>Het laatst uitgegeven product (zolang het bestaat): het doel in de schooldag pakt dit op.</summary>
        public GameObject LastSpawned => spawned.Count > 0 ? spawned[spawned.Count - 1] : null;

        public void Setup(GameObject product, Transform spawn, HingeLid flapLid)
        {
            productPrefab = product;
            spawnPoint = spawn;
            flap = flapLid;
        }

        void Awake() => GetComponent<ButtonFx>().Pressed.AddListener(Dispense);

        void Dispense()
        {
            if (productPrefab == null || spawnPoint == null)
                return;
            spawned.RemoveAll(g => g == null);
            if (spawned.Count >= maxAlive)
                Destroy(spawned[0]);
            spawned.Add(Instantiate(productPrefab, spawnPoint.position, spawnPoint.rotation));
            if (flap != null)
                StartCoroutine(OpenFlapBriefly());
        }

        IEnumerator OpenFlapBriefly()
        {
            flap.SetOpen(true);
            yield return new WaitForSeconds(2.5f);
            flap.SetOpen(false);
        }
    }
}
