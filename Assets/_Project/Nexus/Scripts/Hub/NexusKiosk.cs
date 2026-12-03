using System.Collections.Generic;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    public enum KioskType { PrizeCounter, Terminal }

    /// <summary>Objek fisik hub yang membuka panel saat pemain menekan E di dekatnya (GDD v3.0 pilar 1).</summary>
    public class NexusKiosk : MonoBehaviour
    {
        public static readonly List<NexusKiosk> All = new List<NexusKiosk>();

        [SerializeField] private KioskType _type;
        [SerializeField] private string _label = "Kiosk";
        [SerializeField] private float _radius = 2.6f;

        public KioskType Type => _type;
        public string Label => _label;
        public float Radius => _radius;

        public void Configure(KioskType type, string label)
        {
            _type = type;
            _label = label;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);
    }
}
