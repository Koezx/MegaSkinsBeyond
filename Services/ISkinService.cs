namespace MegaSkins.Services;

/// <summary>A single upstream texture provider (Ely.by, Mojang, ...).</summary>
public interface ISkinSource
{
    /// <summary>Human readable name, used for logging.</summary>
    string Name { get; }

    /// <summary>Returns the skin for <paramref name="username"/>, or null if this source doesn't know it.</summary>
    Task<SkinContext?> GetSkinContextAsync(string username, CancellationToken cancellationToken = default);
}

/// <summary>Resolves a skin by trying every configured <see cref="ISkinSource"/> in registration order.</summary>
public interface ISkinService
{
    Task<byte[]?> GetSkinAsync(string username, CancellationToken cancellationToken = default);
    Task<SkinContext?> GetSkinContextAsync(string username, CancellationToken cancellationToken = default);

    /// <summary>The skin served when no source knows the username.</summary>
    Task<byte[]?> GetDefaultSkinAsync(CancellationToken cancellationToken = default);
}

public record SkinContext(byte[] SkinBytes, bool IsSlim);
