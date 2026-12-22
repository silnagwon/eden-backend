using EdenBackend.InGame;
using EdenBackend.InGame.Utils;

namespace EdenBackend.Card.Interfaces;

public interface ICustomEffect
{
    public void ApplyEffect(object? data = null);
    public bool CheckEffect(object? data = null);
    public bool ValidateData(object? data = null);
}

public interface IDefenseEffect
{
    public void ApplyEffect(InGamePlayer player, InGameTickManager manager);
    public bool CheckEffect(InGamePlayer player, InGameTickManager manager);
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