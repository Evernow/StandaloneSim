using System.Numerics;

namespace AnoMech.Core.Native.Interfaces;

// What the client draws of a character this frame. PartsLoaded: any part of its model is there to
// draw. Drawn: switched on, in the camera's view or not. Switches: GameObject.RenderFlags, a bit for each reason the client has to draw no model or
// nameplate. Opacity: 1 fully there, 0 gone. ModelAt: where the model stands, which should be where
// the character does. Warping: in a server warp the client hasn't finished.
public readonly record struct BodyState(bool HasModel, bool PartsLoaded, bool Drawn, uint Switches, float Opacity, Vector3 ModelAt, bool Warping);
