using UnityEngine;

namespace Heartforge.Gameplay.Shop
{
    [CreateAssetMenu(menuName = "Heartforge/Gameplay/Shop/Shop Offer Table Data", fileName = "ShopOfferTableData")]
    public sealed class ShopOfferTableData : ScriptableObject
    {
        [SerializeField] private ShopOfferData[] _offers;

        public ShopOfferData[] Offers => _offers;
    }
}