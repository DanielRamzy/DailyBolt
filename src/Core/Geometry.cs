using System;

namespace Dailybolt.Core
{
    public struct RectI
    {
        public int X, Y, W, H;

        public RectI(int x, int y, int w, int h)
        {
            X = x; Y = y; W = w; H = h;
        }

        public int Right { get { return X + W; } }
        public int Bottom { get { return Y + H; } }
        public double CenterX { get { return X + W / 2.0; } }
        public double CenterY { get { return Y + H / 2.0; } }

        public RectI Offset(int dx, int dy) { return new RectI(X + dx, Y + dy, W, H); }

        public override string ToString()
        {
            return X + "," + Y + " " + W + "x" + H;
        }
    }

    [Flags]
    public enum Edges { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

    public struct PanelPlacement
    {
        public RectI Window;     // window rect in px (card + transparent inset)
        public bool OpensLeft;
        public bool OpensUp;
        public double OriginX;   // dot center relative to Window, px
        public double OriginY;
    }

    public static class Geometry
    {
        public static int Clamp(int v, int min, int max)
        {
            if (max < min) return min;
            return v < min ? min : (v > max ? max : v);
        }

        public static double Clamp01(double t)
        {
            return t < 0 ? 0 : (t > 1 ? 1 : t);
        }

        public static RectI KeepInside(RectI r, RectI area, int margin)
        {
            r.X = Clamp(r.X, area.X + margin, area.Right - margin - r.W);
            r.Y = Clamp(r.Y, area.Y + margin, area.Bottom - margin - r.H);
            return r;
        }

        // Keeps the dot on screen and, if enabled, pulls it onto any edge within threshold.
        public static RectI Snap(RectI dot, RectI work, int threshold, int margin, bool snap)
        {
            var r = KeepInside(dot, work, snap ? margin : 0);
            if (!snap) return r;
            int dl = r.X - work.X, dr = work.Right - r.Right;
            int dt = r.Y - work.Y, db = work.Bottom - r.Bottom;
            if (Math.Min(dl, dr) <= threshold) r.X = dl <= dr ? work.X + margin : work.Right - margin - r.W;
            if (Math.Min(dt, db) <= threshold) r.Y = dt <= db ? work.Y + margin : work.Bottom - margin - r.H;
            return r;
        }

        public static Edges DockedEdges(RectI dot, RectI work, int margin)
        {
            int tol = margin + 1;
            var e = Edges.None;
            if (dot.X - work.X <= tol) e |= Edges.Left;
            if (work.Right - dot.Right <= tol) e |= Edges.Right;
            if (dot.Y - work.Y <= tol) e |= Edges.Top;
            if (work.Bottom - dot.Bottom <= tol) e |= Edges.Bottom;
            return e;
        }

        // Pushes a docked dot half past one screen edge so only half of it shows. Sides win over
        // top/bottom, so in a corner it sits half-hidden in the side, flush with the corner.
        // `allowed` excludes edges with another monitor (or the taskbar) beyond them.
        public static RectI Tuck(RectI dot, RectI work, int margin, Edges allowed, out Edges tucked)
        {
            tucked = Edges.None;
            var docked = DockedEdges(dot, work, margin) & allowed;
            if ((docked & Edges.Left) != 0) { dot.X = work.X - dot.W / 2; tucked = Edges.Left; }
            else if ((docked & Edges.Right) != 0) { dot.X = work.Right - (dot.W - dot.W / 2); tucked = Edges.Right; }
            else if ((docked & Edges.Top) != 0) { dot.Y = work.Y - dot.H / 2; tucked = Edges.Top; }
            else if ((docked & Edges.Bottom) != 0) { dot.Y = work.Bottom - (dot.H - dot.H / 2); tucked = Edges.Bottom; }
            return dot;
        }

        // Which edge (if any) the dot currently pokes past.
        public static Edges TuckedEdge(RectI dot, RectI work)
        {
            if (dot.X < work.X) return Edges.Left;
            if (dot.Right > work.Right) return Edges.Right;
            if (dot.Y < work.Y) return Edges.Top;
            if (dot.Bottom > work.Bottom) return Edges.Bottom;
            return Edges.None;
        }

        // Projects a release velocity (px/s) forward so a flick carries the dot toward an edge.
        public static RectI Fling(RectI dot, double vx, double vy, double seconds, int maxDistance)
        {
            if (double.IsNaN(vx) || double.IsNaN(vy) || double.IsInfinity(vx) || double.IsInfinity(vy)) return dot;
            double dx = vx * seconds, dy = vy * seconds;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len > maxDistance && len > 0)
            {
                dx *= maxDistance / len;
                dy *= maxDistance / len;
            }
            return dot.Offset((int)Math.Round(dx), (int)Math.Round(dy));
        }

        // Places the list so one corner of the card tucks under the dot, opening toward the
        // roomier side of the screen. The window keeps a transparent inset for the shadow.
        public static PanelPlacement PlacePanel(RectI dot, RectI work, int winW, int maxWinH, int inset, int overlap, int minCardH)
        {
            var p = new PanelPlacement();
            double cx = dot.CenterX, cy = dot.CenterY;
            p.OpensLeft = cx > work.CenterX;
            p.OpensUp = cy > work.CenterY;

            double cornerX = cx + (p.OpensLeft ? -overlap : overlap);
            double cornerY = cy + (p.OpensUp ? -overlap : overlap);

            int cardW = winW - 2 * inset;
            int maxCardH = maxWinH - 2 * inset;
            int room = (int)Math.Floor(p.OpensUp ? cornerY - work.Y : work.Bottom - cornerY);
            int cardH = Math.Max(Math.Min(maxCardH, room), Math.Min(minCardH, maxCardH));

            int cardX = (int)Math.Round(p.OpensLeft ? cornerX - cardW : cornerX);
            int cardY = (int)Math.Round(p.OpensUp ? cornerY - cardH : cornerY);
            var card = KeepInside(new RectI(cardX, cardY, cardW, cardH), work, 0);

            p.Window = new RectI(card.X - inset, card.Y - inset, cardW + 2 * inset, cardH + 2 * inset);
            p.OriginX = cx - p.Window.X;
            p.OriginY = cy - p.Window.Y;
            return p;
        }

        public static double EaseOutCubic(double t)
        {
            double u = 1 - Clamp01(t);
            return 1 - u * u * u;
        }

        public static double EaseOutBack(double t, double s)
        {
            t = Clamp01(t) - 1;
            return t * t * ((s + 1) * t + s) + 1;
        }
    }
}
