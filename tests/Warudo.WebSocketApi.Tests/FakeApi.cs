using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Warudo.WebSocketApi.Tests;

/// <summary>
/// The plugin's side of the API: remembers each call with its arguments, and answers with what a test sets. A method with
/// a result nobody set fails as one of Warudo's would.
/// </summary>
internal sealed class FakeApi : IWarudoApi
{
    private readonly ConcurrentDictionary<string, object> _answers = new(StringComparer.Ordinal);

    public ConcurrentQueue<Call> Calls { get; } = new();

    public ISceneApi Scene => Group<ISceneApi>();

    public IPluginsApi Plugins => Group<IPluginsApi>();

    public IAssetsApi Assets => Group<IAssetsApi>();

    public IEntitiesApi Entities => Group<IEntitiesApi>();

    public INodesApi Nodes => Group<INodesApi>();

    public IBlueprintsApi Blueprints => Group<IBlueprintsApi>();

    public ICharactersApi Characters => Group<ICharactersApi>();

    public IGameObjectsApi GameObjects => Group<IGameObjectsApi>();

    public IUiApi Ui => Group<IUiApi>();

    /// <summary>Sets what a method answers, by the names of its group and itself.</summary>
    public FakeApi Answers<T>(string method, T result)
    {
        _answers[method] = Task.FromResult(result);
        return this;
    }

    public FakeApi Fails(string method, Exception exception)
    {
        _answers[method] = exception;
        return this;
    }

    /// <summary>Takes the oldest call, which has to be of the method, and returns one of its arguments.</summary>
    public T Took<T>(string method, int argument) =>
        Assert.IsInstanceOfType<T>(Took(method)[argument]);

    /// <summary>Takes the oldest call, which has to be of the method, and returns its arguments.</summary>
    public object?[] Took(string method)
    {
        Assert.IsTrue(Calls.TryDequeue(out Call? call));
        Assert.AreEqual(method, call.Method);
        return call.Arguments;
    }

    private T Group<T>()
        where T : class
    {
        T proxy = DispatchProxy.Create<T, Recorder>();
        ((Recorder)(object)proxy).Api = this;
        return proxy;
    }

    internal sealed record Call(string Method, object?[] Arguments);

    /// <summary>Stands for one group of methods.</summary>
    [SuppressMessage("Performance", "CA1812", Justification = "The proxies derive from it.")]
    [SuppressMessage("Performance", "CA1852", Justification = "The proxies derive from it.")]
    internal class Recorder : DispatchProxy
    {
        public FakeApi? Api { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (Api is not { } api || targetMethod is not { DeclaringType: { } group })
            {
                throw new InvalidOperationException("The proxy was not made by a FakeApi.");
            }

            string name = $"{group.Name[1..^3]}.{targetMethod.Name}";
            api.Calls.Enqueue(new(name, args ?? []));
            return
                !api._answers.TryGetValue(name, out object? answer)
                && targetMethod.ReturnType == typeof(Task)
                ? Task.CompletedTask
                : answer switch
                {
                    Exception failure => throw failure,
                    null => throw new InvalidOperationException($"Nobody set what {name} answers."),
                    _ => answer,
                };
        }
    }
}
