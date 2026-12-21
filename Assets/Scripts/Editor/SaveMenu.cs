using UnityEditor;

namespace APC.EditorTools
{
    /// <summary>세이브 메뉴 (R5-2: GameSave의 `#if UNITY_EDITOR` 메뉴를 옮김 — Game 층은 Services를 모른다).</summary>
    static class SaveMenu
    {
        /// <summary>로컬은 바로, 서버는 다음 연결 때 지운다 (Play 밖에서도 됨).</summary>
        [MenuItem("APC/Save/Delete Save")]
        static void DeleteSave()
        {
            var running = UnityEngine.Object.FindFirstObjectByType<Server.ServerService>(); // Play 중이면 서버도 지금 지움
            if (running != null) running.Delete();
            else Server.ServerService.DeleteLocal();
        }
    }
}
