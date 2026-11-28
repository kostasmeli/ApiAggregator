using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Models;

public sealed class UserCredentials
{
    [Required] public string Username { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}
