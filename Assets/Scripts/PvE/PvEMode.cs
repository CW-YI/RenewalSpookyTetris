/// <summary>
/// PvE 프로토타입의 진입 상태를 관리합니다.
/// 실제 테트리스 플레이는 기존 LocalTetris 씬의 1P 보드를 재사용합니다.
/// </summary>
public static class PvEMode
{
    public const string CharacterSelectScene = "LocalCharacterSelect";
    public const string GameScene = "LocalTetris";

    public static bool IsActive { get; private set; }

    public static void Begin()
    {
        LocalTwoPlayerMode.End();
        IsActive = true;
    }

    public static void End()
    {
        IsActive = false;
    }
}
