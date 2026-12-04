using CommunityToolkit.Mvvm.ComponentModel;

namespace LuauEngine.Editor.Core.Models;

public partial class TransformState : ObservableObject
{
    [ObservableProperty]
    private double positionX;

    [ObservableProperty]
    private double positionY;

    [ObservableProperty]
    private double positionZ;

    [ObservableProperty]
    private double rotationX;

    [ObservableProperty]
    private double rotationY;

    [ObservableProperty]
    private double rotationZ;

    [ObservableProperty]
    private double scaleX = 1.0;

    [ObservableProperty]
    private double scaleY = 1.0;

    [ObservableProperty]
    private double scaleZ = 1.0;

    public TransformState Clone()
    {
        return new TransformState
        {
            PositionX = PositionX,
            PositionY = PositionY,
            PositionZ = PositionZ,
            RotationX = RotationX,
            RotationY = RotationY,
            RotationZ = RotationZ,
            ScaleX = ScaleX,
            ScaleY = ScaleY,
            ScaleZ = ScaleZ
        };
    }
}
