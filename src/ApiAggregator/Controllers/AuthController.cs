using ApiAggregator.Auth;
using ApiAggregator.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Controllers;

[ApiController]
[AllowAnonymous]
public class AuthController(IOptions<UserCredentials> credentials, TokenService tokens) : ControllerBase
{
    [HttpPost("/auth/token")]
    public IActionResult Token(TokenRequest request)
    {
        var u = credentials.Value;
        return request.Username == u.Username && request.Password == u.Password
            ? Ok(tokens.Issue(u.Username))
            : Problem(statusCode: 401, title: "Invalid credentials");
    }
}
