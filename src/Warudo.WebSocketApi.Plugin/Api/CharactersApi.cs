using Warudo.Plugins.Core.Assets.Character;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class CharactersApi : ICharactersApi
{
    public Task<string[]> ExpressionsAsync(Guid characterId) =>
        Task.FromResult(SceneObjects.Character(characterId).ExpressionNames.ToArray());

    public Task<string[]> ActiveExpressionsAsync(Guid characterId) =>
        Task.FromResult(SceneObjects.Character(characterId).ActiveExpressions.ToArray());

    public Task SetExpressionAsync(Guid characterId, string name, bool active, bool? transient)
    {
        CharacterAsset character = SceneObjects.Character(characterId);
        if (!character.HasExpression(name))
        {
            throw RpcException.NotFound(
                $"The character {character.Name} has no expression '{name}'."
            );
        }

        if (active)
        {
            character.EnterExpression(name, transient ?? false);
        }
        else
        {
            character.ExitExpression(name);
        }

        return Task.CompletedTask;
    }

    public Task ExitAllExpressionsAsync(Guid characterId, bool? fade)
    {
        SceneObjects.Character(characterId).ExitAllExpressions(fade ?? true);
        return Task.CompletedTask;
    }
}
