using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using BudgetManager.Application.Interfaces;
using BudgetManager.Infrastructure.Auth.Models;
using Microsoft.Extensions.Options;

namespace BudgetManager.Infrastructure.Auth.Services;

public class SessionTokenGenerator(IOptions<SessionSettings> options) : ISessionTokenGenerator
{
    private const int TokenBytes = 32;

    public TimeSpan Lifetime => TimeSpan.FromDays(options.Value.LifetimeDays);

    public string Generate()
        => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

    public string Hash(string token)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
