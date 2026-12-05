using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public static partial class ComponentFieldCatalog
{
    private const double MaximumUnitValue = 1.0;

    private static List<ComponentField> RigidbodyFields(RigidbodyComponent rigidbody)
    {
        return new List<ComponentField>
        {
            ComponentField.Enum(
                nameof(RigidbodyComponent.BodyType),
                "Body type",
                () => rigidbody.BodyType,
                value => rigidbody.BodyType = value),
            ComponentField.Number(
                nameof(RigidbodyComponent.Mass),
                "Mass",
                () => rigidbody.Mass,
                value => rigidbody.Mass = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(RigidbodyComponent.LinearDamping),
                "Linear damping",
                () => rigidbody.LinearDamping,
                value => rigidbody.LinearDamping = value,
                minimum: 0.0,
                maximum: MaximumUnitValue),
            ComponentField.Number(
                nameof(RigidbodyComponent.AngularDamping),
                "Angular damping",
                () => rigidbody.AngularDamping,
                value => rigidbody.AngularDamping = value,
                minimum: 0.0,
                maximum: MaximumUnitValue),
            ComponentField.Boolean(
                nameof(RigidbodyComponent.UseGravity),
                "Use gravity",
                () => rigidbody.UseGravity,
                value => rigidbody.UseGravity = value),
            ComponentField.Boolean(
                nameof(RigidbodyComponent.FreezeRotation),
                "Freeze rotation",
                () => rigidbody.FreezeRotation,
                value => rigidbody.FreezeRotation = value)
        };
    }

    private static List<ComponentField> ColliderFields(ColliderComponent collider)
    {
        List<ComponentField> fields = new();
        switch (collider)
        {
            case BoxColliderComponent box:
                fields.Add(ComponentField.Vector3(
                    nameof(BoxColliderComponent.Size),
                    "Size",
                    () => box.Size,
                    value => box.Size = value));
                break;
            case SphereColliderComponent sphere:
                fields.Add(RadiusField(() => sphere.Radius, value => sphere.Radius = value));
                break;
            case CapsuleColliderComponent capsule:
                fields.Add(RadiusField(() => capsule.Radius, value => capsule.Radius = value));
                fields.Add(ComponentField.Number(
                    nameof(CapsuleColliderComponent.Length),
                    "Length",
                    () => capsule.Length,
                    value => capsule.Length = value,
                    minimum: 0.0));
                break;
        }

        fields.Add(ComponentField.Vector3(
            nameof(ColliderComponent.Center),
            "Center",
            () => collider.Center,
            value => collider.Center = value));
        fields.Add(TriggerField(() => collider.IsTrigger, value => collider.IsTrigger = value));
        fields.Add(LayerField(() => collider.Layer, value => collider.Layer = value));
        fields.Add(CollidesWithField(() => collider.CollidesWith, value => collider.CollidesWith = value));
        return fields;
    }

    private static List<ComponentField> Rigidbody2DFields(Rigidbody2DComponent rigidbody)
    {
        return new List<ComponentField>
        {
            ComponentField.Enum(
                nameof(Rigidbody2DComponent.BodyType),
                "Body type",
                () => rigidbody.BodyType,
                value => rigidbody.BodyType = value),
            ComponentField.Number(
                nameof(Rigidbody2DComponent.Mass),
                "Mass",
                () => rigidbody.Mass,
                value => rigidbody.Mass = value,
                minimum: 0.0),
            ComponentField.Number(
                nameof(Rigidbody2DComponent.GravityScale),
                "Gravity scale",
                () => rigidbody.GravityScale,
                value => rigidbody.GravityScale = value),
            ComponentField.Number(
                nameof(Rigidbody2DComponent.LinearDamping),
                "Linear damping",
                () => rigidbody.LinearDamping,
                value => rigidbody.LinearDamping = value,
                minimum: 0.0,
                maximum: MaximumUnitValue)
        };
    }

    private static List<ComponentField> Collider2DFields(Collider2DComponent collider)
    {
        List<ComponentField> fields = new();
        switch (collider)
        {
            case BoxCollider2DComponent box:
                fields.Add(ComponentField.Vector2(
                    nameof(BoxCollider2DComponent.Size),
                    "Size",
                    () => box.Size,
                    value => box.Size = value));
                break;
            case CircleCollider2DComponent circle:
                fields.Add(RadiusField(() => circle.Radius, value => circle.Radius = value));
                break;
        }

        fields.Add(ComponentField.Vector2(
            nameof(Collider2DComponent.Offset),
            "Offset",
            () => collider.Offset,
            value => collider.Offset = value));
        fields.Add(TriggerField(() => collider.IsTrigger, value => collider.IsTrigger = value));
        fields.Add(LayerField(() => collider.Layer, value => collider.Layer = value));
        fields.Add(CollidesWithField(() => collider.CollidesWith, value => collider.CollidesWith = value));
        fields.Add(ComponentField.Number(
            nameof(Collider2DComponent.Friction),
            "Friction",
            () => collider.Friction,
            value => collider.Friction = value,
            minimum: 0.0,
            maximum: MaximumUnitValue));
        fields.Add(ComponentField.Number(
            nameof(Collider2DComponent.Bounciness),
            "Bounciness",
            () => collider.Bounciness,
            value => collider.Bounciness = value,
            minimum: 0.0,
            maximum: MaximumUnitValue));
        return fields;
    }

    private static ComponentField RadiusField(Func<double> getter, Action<double> setter)
    {
        return ComponentField.Number("Radius", "Radius", getter, setter, minimum: 0.0);
    }

    private static ComponentField TriggerField(Func<bool> getter, Action<bool> setter)
    {
        return ComponentField.Boolean("IsTrigger", "Is trigger", getter, setter);
    }

    private static ComponentField LayerField(Func<int> getter, Action<int> setter)
    {
        return ComponentField.Integer(
            "Layer",
            "Layer",
            () => getter(),
            value => setter((int)value),
            0,
            ColliderComponent.MaximumLayer);
    }

    // collides-with is a 32-bit layer mask, edited as its plain decimal value
    private static ComponentField CollidesWithField(Func<uint> getter, Action<uint> setter)
    {
        return ComponentField.Integer(
            "CollidesWith",
            "Collides with",
            () => getter(),
            value => setter((uint)value),
            0,
            uint.MaxValue);
    }
}
