using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace fisola.Content.Hud
{
    // 이번 프레임의 마우스 입력 (누른 순간 / 뗀 순간)
    internal readonly struct HudInput
    {
        public readonly Point Mouse;
        public readonly bool Pressed;        // 왼쪽 버튼을 누른 순간
        public readonly bool Released;       // 왼쪽 버튼을 뗀 순간
        public readonly bool RightPressed;   // 오른쪽 버튼을 누른 순간

        public HudInput(Point mouse, bool pressed, bool released, bool rightPressed)
        {
            Mouse = mouse;
            Pressed = pressed;
            Released = released;
            RightPressed = rightPressed;
        }
    }

    // ================================================================
    //  HUD 화면 한 장 (왼쪽 버튼 한 칸 + 오른쪽 내용)
    //   - 이 클래스를 상속한 클래스는 FeedHudSystem이 자동으로 찾아서 등록합니다.
    //   - 새 화면을 추가할 때는 파일 하나만 만들고 Slot(왼쪽 몇 번째 칸인지)만 정하면 됩니다.
    //   - Slot은 0부터 (0 = 1번 칸). HudFrame.png에 그려진 칸 수(7칸)를 넘으면 표시되지 않습니다.
    // ================================================================
    internal abstract class HudPage
    {
        public abstract int Slot { get; }

        // 불러오기 / 정리 (그림 등). Load는 서버에서는 불리지 않습니다.
        public virtual void Load() { }
        public virtual void Unload() { }

        // HUD 전체를 열 때 / 닫을 때
        public virtual void OnHudOpen() { }
        public virtual void OnHudClose() { }

        // 이 화면으로 들어올 때 / 다른 화면으로 나갈 때
        public virtual void OnEnter() { }
        public virtual void OnLeave() { }

        // 잠겨 있으면 버튼이 밝아지지 않고 눌러도 들어가지 않습니다.
        public virtual bool IsUnlocked(Player player) => true;

        // 왼쪽 버튼 위에 마우스를 올렸을 때의 안내 문구
        public abstract string ButtonTip(Player player);

        // HUD가 열려 있는 동안 매 프레임 (어느 화면이든)
        public virtual void UpdateAlways() { }

        // 이 화면이 열려 있을 때만 매 프레임
        public virtual void Update(Player player, HudInput input) { }

        public abstract void DrawButtonIcon(SpriteBatch sb, Player player, Rectangle button, bool hover);
        public abstract void Draw(SpriteBatch sb, Player player, Point mouse, float textScale, ref string tip);
    }
}
