namespace SpaceBattle.Server.Application.Serialization;

public interface IConnectionSink
{
    void Send(string json);
}
