namespace SpaceBattle.Server.Application.Serialization;

public interface IResponsePublisher
{
    void Publish(ResponseMessage response);
}
