using System.Linq;
using APC.Site;
using VContainer;

namespace APC.UI
{
    /// <summary>상점 추가 안내 (N1-5, GDD 11.3): 센터 업그레이드 연출이 끝나면 새로 열린 건물을 창 하나로 알리고 `상점으로`는 구매 화면을 바로 연다.</summary>
    public static class ShopNews
    {
        public static void Attach(IObjectResolver resolver)
        {
            var shop = resolver.Resolve<CenterShop>();
            var dialogs = resolver.Resolve<CenterDialogs>();
            var page = UnityEngine.Object.FindFirstObjectByType<ObjectBuyPage>(UnityEngine.FindObjectsInactive.Include);
            resolver.Resolve<SiteExpansion>().Upgraded += level =>
            {
                var opened = shop.OpenedAt(level);
                if (opened.Count == 0) return;
                dialogs.Show("새 건물이 열렸어요!", string.Join(" · ", opened.Select(d => d.displayName)), opened[0].icon, "상점으로", page.OpenAlone);
            };
        }
    }
}
