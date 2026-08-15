using UnityEngine;

/// <summary>
/// 한 PC에서 두 플레이어가 함께 플레이할 때만 사용하는 런타임 상태입니다.
/// 온라인 매칭 상태와 분리해 기존 온라인 흐름에 영향을 주지 않습니다.
/// </summary>
public static class LocalTwoPlayerMode
{
    public const string CharacterSelectScene = "LocalCharacterSelect";
    public const string GameScene = "LocalTetris";

    public static bool IsActive { get; private set; }
    public static int SelectingPlayer { get; set; } = 1;
    public static string Player1Character { get; set; } = "Random";
    public static string Player2Character { get; set; } = "Random";

    public static void Begin()
    {
        IsActive = true;
        SelectingPlayer = 1;
        Player1Character = "Random";
        Player2Character = "Random";
    }

    public static void End()
    {
        IsActive = false;
        SelectingPlayer = 1;
        Player1Character = "Random";
        Player2Character = "Random";
    }

    public static bool IsCharacter(int player, string characterName)
    {
        if (!IsActive) return OnlineManager.LocalSelectedCharacterName == characterName;
        return (player == 1 ? Player1Character : Player2Character) == characterName;
    }

    public static KeyCode ActiveSkillKey(int player)
    {
        return player == 1 ? KeyCode.E : KeyCode.RightControl;
    }
}
