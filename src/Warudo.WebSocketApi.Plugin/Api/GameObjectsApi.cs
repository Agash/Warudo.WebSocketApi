using System.Globalization;
using UnityEngine;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class GameObjectsApi : IGameObjectsApi
{
    private const int DefaultDepth = 8;

    public Task<GameObjectInfo> HierarchyAsync(Guid assetId, int? depth) =>
        Task.FromResult(
            Describe(
                SceneObjects.Object(assetId, string.Empty),
                string.Empty,
                depth ?? DefaultDepth
            )
        );

    public Task SetActiveAsync(Guid assetId, string path, bool active)
    {
        SceneObjects.Object(assetId, path).gameObject.SetActive(active);
        return Task.CompletedTask;
    }

    public Task SetBlendShapeAsync(Guid assetId, string path, string name, double weight)
    {
        SkinnedMeshRenderer renderer = SceneObjects.Component<SkinnedMeshRenderer>(
            assetId,
            path,
            "mesh with blend shapes"
        );
        int index = Array.IndexOf(BlendShapes(renderer), name);
        if (index < 0)
        {
            throw RpcException.NotFound($"The object '{path}' has no blend shape '{name}'.");
        }

        renderer.SetBlendShapeWeight(index, (float)weight);
        return Task.CompletedTask;
    }

    public Task SetMaterialNumberAsync(
        Guid assetId,
        string path,
        string property,
        double value,
        int? materialIndex
    )
    {
        FindMaterial(assetId, path, property, materialIndex).SetFloat(property, (float)value);
        return Task.CompletedTask;
    }

    public Task SetMaterialColorAsync(
        Guid assetId,
        string path,
        string property,
        double[] value,
        int? materialIndex
    )
    {
        FindMaterial(assetId, path, property, materialIndex).SetColor(property, Four(value));
        return Task.CompletedTask;
    }

    public Task SetMaterialVectorAsync(
        Guid assetId,
        string path,
        string property,
        double[] value,
        int? materialIndex
    )
    {
        FindMaterial(assetId, path, property, materialIndex).SetVector(property, Four(value));
        return Task.CompletedTask;
    }

    private static string[] BlendShapes(SkinnedMeshRenderer renderer)
    {
        Mesh? mesh = renderer.sharedMesh;
        return mesh.IsGone()
            ? []
            : [.. Enumerable.Range(0, mesh.blendShapeCount).Select(mesh.GetBlendShapeName)];
    }

    private static GameObjectInfo Describe(Transform transform, string path, int depth) =>
        new(
            transform.name,
            path,
            transform.gameObject.activeSelf,
            transform.TryGetComponent(out SkinnedMeshRenderer skinned) ? BlendShapes(skinned) : [],
            transform.TryGetComponent(out Renderer renderer)
                ?
                [
                    .. renderer.sharedMaterials.Select(static m =>
                        m.IsGone() ? string.Empty : m.name
                    ),
                ]
                : [],
            depth <= 0
                ? []
                :
                [
                    .. transform
                        .Cast<Transform>()
                        .Select(c =>
                            Describe(c, path.Length == 0 ? c.name : $"{path}/{c.name}", depth - 1)
                        ),
                ]
        );

    private static Material FindMaterial(Guid assetId, string path, string property, int? index)
    {
        Material[] materials = SceneObjects
            .Component<Renderer>(assetId, path, "materials")
            .materials;
        Material material = materials.ElementAtOrDefault(index ?? 0)
            ?? throw RpcException.NotFound(
                $"The object '{path}' has {materials.Length.ToString(CultureInfo.InvariantCulture)} materials."
            );
        return material.HasProperty(property)
            ? material
            : throw RpcException.NotFound(
                $"The material '{material.name}' has no property '{property}'."
            );
    }

    private static Vector4 Four(double[] value) =>
        value.Length == 4
            ? new Vector4((float)value[0], (float)value[1], (float)value[2], (float)value[3])
            : throw RpcException.InvalidParameters("The value is a list of four numbers.");
}
