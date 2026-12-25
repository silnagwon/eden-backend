using EdenBackend.InGame;
using EdenBackend.InGame.Utils;

namespace EdenBackend.Card.Interfaces;

public interface IDefenseEffect
{
    public void ApplyEffect(InGamePlayer player);
    public bool CheckEffect(InGamePlayer player);
}

public interface ILootEffect
{
    public void ApplyEffect(InGamePlayer user, InGamePlayer target, CardManager manager);
    public bool CheckEffect(InGamePlayer user, InGamePlayer target, CardManager manager);
}

public interface IDistributionEffect
{
    public void ApplyEffect(InGamePlayer player, CardManager manager);
    public bool CheckEffect(InGamePlayer player, CardManager manager);
}