using Lemons.Game.Customers;
using Lemons.Game.Staff;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>
    /// El local de un negocio en la ciudad (§5.1): cerrado con persiana y cartel de "Se traspasa" hasta que se
    /// abre; luego, mostrador, cola de clientes y plantilla. Solo lee la simulación.
    /// </summary>
    public sealed class VenueView : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private string businessId;
        [SerializeField] private GameObject closedParts;
        [SerializeField] private GameObject openParts;
        [SerializeField] private CustomerManager customers;
        [SerializeField] private StaffPresenter staff;
        [SerializeField] private Transform workPose;
        [SerializeField] private Transform counterPoint;

        public string BusinessId => businessId;
        public CustomerManager Customers => customers;
        public StaffPresenter Staff => staff;
        public Transform WorkPose => workPose;
        public Vector3 CounterPoint => counterPoint != null ? counterPoint.position : transform.position;
        public bool IsOpen => boot.Ctx.Sim.State.Businesses.ContainsKey(businessId);

        private bool? shownOpen;

        public void Refresh()
        {
            bool open = IsOpen;
            if (shownOpen == open) return;
            shownOpen = open;
            if (closedParts != null) closedParts.SetActive(!open);
            if (openParts != null) openParts.SetActive(open);
            if (customers != null) customers.enabled = open;
            if (staff != null) staff.enabled = open;
        }
    }
}
