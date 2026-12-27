namespace Sector17
{
    /// <summary>A completed scan certifies no missing cells for one immutable world-layout ring.
    /// Invalidate whenever a resident cell is removed or the world is reset.</summary>
    internal struct SectorRingCompletion
    {
        bool complete;
        int x,z;
        internal bool IsComplete(int centerX,int centerZ) => complete && x==centerX && z==centerZ;
        internal void MarkComplete(int centerX,int centerZ) { x=centerX; z=centerZ; complete=true; }
        internal void Invalidate() => complete=false;
    }
}
