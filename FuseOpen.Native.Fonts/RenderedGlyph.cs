namespace FuseOpen.Native.Fonts
{
    public struct RenderedGlyph
    {
        public float AdvanceX, AdvanceY;
        public float BearingX, BearingY;
        public int Width, Height;
        public byte[] Bitmap;
    }
}