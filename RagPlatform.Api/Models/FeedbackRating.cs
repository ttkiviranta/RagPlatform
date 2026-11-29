using System.Text.Json.Serialization;

namespace RagPlatform.Api.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FeedbackRating
{
    Helpful,
    NotHelpful
}
