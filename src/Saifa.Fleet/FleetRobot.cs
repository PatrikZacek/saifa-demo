using Saifa.Arcl;

namespace Saifa.Fleet;

/// <summary>What the fleet rules need to know about one robot.</summary>
public sealed record FleetRobot(string Name, bool Online, RobotStatus Status);
