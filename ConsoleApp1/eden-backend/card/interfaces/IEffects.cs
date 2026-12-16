namespace EdenBackend.Card.Interfaces;

public interface ICustomEffect
{
    public void ApplyEffect(object? data = null);
    public bool CheckEffect(object? data = null);
    public bool ValidateData(object? data = null);
}

public interface IDefenseEffect
{
    public void ApplyEffect(Player player);
    public bool CheckEffect(Player player);
}

public interface ILootEffect
{
    public void ApplyEffect(Player user, Player target, ushort cardInstanceId, CardManager manager);
    public bool CheckEffect(Player user, Player target, ushort cardInstanceId, CardManager manager);
}

public interface IDistributionEffect
{
    public void ApplyEffect(Player player, CardManager manager);
    public bool CheckEffect(Player player, CardManager manager);
}