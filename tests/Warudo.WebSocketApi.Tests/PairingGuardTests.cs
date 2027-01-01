namespace Warudo.WebSocketApi.Tests;

/// <summary>Who may pair, and how often a wrong token may be tried.</summary>
[TestClass]
public sealed class PairingGuardTests
{
    private const string Stranger = "192.168.1.30";

    private readonly PairingGuard _guard;
    private TimeSpan _now = TimeSpan.FromHours(1);

    public PairingGuardTests() => _guard = new("secret", () => _now);

    [TestMethod]
    public void Check_AfterTooManyWrongTokens_RefusesEvenTheRightOneUntilTheWaitIsOver()
    {
        Guess(PairingGuard.AllowedMistakes);

        Assert.AreEqual(RpcErrorCode.TooManyAttempts, Refusal("secret"));
        _now += PairingGuard.Wait - TimeSpan.FromSeconds(1);
        Assert.AreEqual(RpcErrorCode.TooManyAttempts, Refusal("guess"));

        _now += TimeSpan.FromSeconds(1);
        _guard.Check(Stranger, "secret");
    }

    [TestMethod]
    public void Check_AnotherAddress_DoesNotWait()
    {
        Guess(PairingGuard.AllowedMistakes);

        _guard.Check("192.168.1.31", "secret");
    }

    [TestMethod]
    public void Check_TheRightToken_ForgetsTheMistakesBefore()
    {
        Guess(PairingGuard.AllowedMistakes - 1);
        _guard.Check(Stranger, "secret");

        Guess(PairingGuard.AllowedMistakes);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("secre")]
    [DataRow("secret!")]
    [DataRow("SECRET")]
    public void Check_AnotherToken_IsRefused(string token) =>
        Assert.AreEqual(RpcErrorCode.Unauthorized, Refusal(token));

    [TestMethod]
    public void Check_ThePluginHasNoToken_LetsNobodyPair()
    {
        PairingGuard guard = new(token: string.Empty, () => _now);

        _ = Assert.ThrowsExactly<RpcException>(() => guard.Check(Stranger, string.Empty));
    }

    private void Guess(int times)
    {
        for (int i = 0; i < times; i++)
        {
            Assert.AreEqual(RpcErrorCode.Unauthorized, Refusal("guess"));
        }
    }

    private RpcErrorCode Refusal(string token) =>
        Assert.ThrowsExactly<RpcException>(() => _guard.Check(Stranger, token)).Code;
}
