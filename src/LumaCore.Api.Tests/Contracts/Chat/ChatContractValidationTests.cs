using System.ComponentModel.DataAnnotations;
using LumaCore.Api.Contracts.Chat;

namespace LumaCore.Api.Tests.Contracts.Chat;

public sealed class ChatContractValidationTests
{
    [Fact]
    public void SendChatMessageRequest_AcceptsValidContentWithoutConversationId()
    {
        var request = new SendChatMessageRequest { Content = "Olá, Luma." };

        var errors = Validate(request);

        Assert.Empty(errors);
        Assert.Null(request.ConversationId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void SendChatMessageRequest_RejectsEmptyContent(string content)
    {
        var request = new SendChatMessageRequest { Content = content };

        Assert.NotEmpty(Validate(request));
    }

    [Fact]
    public void SendChatMessageRequest_RejectsContentLongerThanContractLimit()
    {
        var request = new SendChatMessageRequest { Content = new string('a', 12_001) };

        Assert.Contains(Validate(request), error =>
            error.MemberNames.Contains(nameof(SendChatMessageRequest.Content)));
    }

    [Fact]
    public void SendChatMessageRequest_AcceptsConversationLocatorWithinLimit()
    {
        var request = new SendChatMessageRequest
        {
            ConversationId = "conversation-123",
            Content = "Continuar conversa"
        };

        Assert.Empty(Validate(request));
    }

    [Fact]
    public void SendChatMessageRequest_RejectsConversationLocatorLongerThanLimit()
    {
        var request = new SendChatMessageRequest
        {
            ConversationId = new string('c', 129),
            Content = "Continuar conversa"
        };

        Assert.Contains(Validate(request), error =>
            error.MemberNames.Contains(nameof(SendChatMessageRequest.ConversationId)));
    }

    [Fact]
    public void SendChatMessageResponse_PreservesConversationAndTimestamp()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var response = new SendChatMessageResponse("conversation-123", "Resposta", createdAt);

        Assert.Equal("conversation-123", response.ConversationId);
        Assert.Equal("Resposta", response.Reply);
        Assert.Equal(createdAt, response.CreatedAt);
    }

    private static List<ValidationResult> Validate(object instance)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(
            instance,
            new ValidationContext(instance),
            results,
            validateAllProperties: true);
        return results;
    }
}
