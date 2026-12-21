namespace APC.Contracts
{
    /// <summary>사장실 기능 오브젝트 (M56-3): Hr = 인사 책상, Office = 센터 모형 탁자(옛 사무실 컴퓨터), Boss = 컴퓨터(사장 강화), Phone = 주문 전화기. 씬 · 프리팹에 숫자로 저장돼 순서를 바꾸지 않는다.</summary>
    public enum Desk { Hr, Office, Boss, Phone }

    /// <summary>책상 화면 (R5-2): 컴퓨터(`ContractPC`)는 이것만 보고, 구현(`UI.ContractPopup`)은 UI 층에 있다.</summary>
    public interface IDeskScreen
    {
        /// <summary>그 책상의 탭으로 연다.</summary>
        void Open(Desk desk);
    }
}
