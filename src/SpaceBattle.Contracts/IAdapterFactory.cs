namespace SpaceBattle;

public interface IAdapterFactory<T>
{
    T Create(IGameItem item);
}
