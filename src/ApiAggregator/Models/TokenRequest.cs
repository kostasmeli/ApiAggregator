using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Models;

public sealed record TokenRequest([Required] string Username, [Required] string Password);
