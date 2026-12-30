namespace CoopTool
{
    static class DuelHealth
    {
        static PlayerData data;
        static int red;
        static Il2CppSystem.Collections.Generic.List<PlayerData.HealthPointInfo> extra, shields;

        internal static bool Active => data != null;

        internal static bool Out => data != null && data.GetCurrentHP(true) <= 0 &&
            !data.CheckHaveShield() && !data.CheckHaveHeart() && !data.CheckHaveSpecial();

        internal static void Begin()
        {
            End();
            SharedClear.Finish();
            data = PlayerData.Instance;
            if (data == null) return;
            red = data.GetCurrentHP(true);
            extra = PlayerData.CopyHealthPoints(data.ExtraHP);
            shields = PlayerData.CopyHealthPoints(data.Shields);
            data.SetCurrentHP(999);
            Health.Restore();
        }

        internal static void Hit() => data?.TakeDamage(1, new PlayerTakeDamageInfo(1));

        internal static void End()
        {
            if (data == null) return;
            Put(data.ExtraHP, extra);
            Put(data.Shields, shields);
            data.SetCurrentHP(red - data.GetCurrentHP(true));
            data = null;
            Health.Restore();
        }

        static void Put(Il2CppSystem.Collections.Generic.List<PlayerData.HealthPointInfo> into,
            Il2CppSystem.Collections.Generic.List<PlayerData.HealthPointInfo> kept)
        {
            into.Clear();
            for (int i = 0; i < kept.Count; i++) into.Add(kept[i]);
        }
    }
}
