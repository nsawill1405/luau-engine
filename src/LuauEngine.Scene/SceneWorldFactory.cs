namespace LuauEngine.Scene;

public static class SceneWorldFactory
{
    public static EcsWorld CreateWorld(SceneDocument scene)
    {
        SceneValidator.Validate(scene);

        var world = new EcsWorld();
        var entities = new Dictionary<SceneObjectId, Entity>();
        foreach (var sceneObject in scene.Objects)
        {
            entities.Add(sceneObject.Id, world.CreateEntity());
        }

        foreach (var sceneObject in scene.Objects)
        {
            var entity = entities[sceneObject.Id];
            world.AddComponent(entity, new NameComponent(sceneObject.Name));
            world.AddComponent(entity, new SceneObjectReferenceComponent(sceneObject.Id));
            if (sceneObject.ParentId != null)
            {
                world.AddComponent(entity, new HierarchyComponent(entities[sceneObject.ParentId.Value]));
            }

            foreach (var component in sceneObject.Components)
            {
                world.AddComponent(entity, component.Clone());
            }
        }

        return world;
    }
}
