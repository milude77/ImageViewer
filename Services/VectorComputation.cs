using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using Point = System.Windows.Point;


//向量计算的静态工具类
namespace ImageViewer.Services
{
    public static class VectorComputation
    {
        public static Point[] ArrowVectorComputation(Point from, Point to, double thickness, out double ofx, out double ofy, double headLength = 15, double headAngleDeg = 45)
        {
            double dx = to.X - from.X;
            double dy = to.Y - from.Y;

            ofx = 0.0;
            ofy = 0.0;

            double len = Math.Sqrt(dx * dx + dy * dy);

            if (len < 1) return new[] { to, to };
            //单位向量
            double ux = dx / len;
            double uy = dy / len;

            double angle = headAngleDeg * Math.PI / 180.0;

            double cosA = Math.Cos(angle);
            double sinA = Math.Sin(angle);

            //左翼旋转目标向量
            double lx = ux * cosA - uy * sinA;
            double ly = ux * sinA + uy * cosA;

            //右翼旋转目标变量
            double rx = ux * cosA + uy * sinA;
            double ry = -ux * sinA + uy * cosA;

            Point leftWing = new Point(to.X - headLength * lx, to.Y - headLength * ly);
            Point rightWing = new Point(to.X - headLength * rx, to.Y - headLength * ry);

            //垂直偏移角
            double WingOffest = 90 * Math.PI / 180;
            double offestCosA = Math.Cos(WingOffest);
            double offestSinA = Math.Sin(WingOffest);

            //垂直偏转向量
            ofx = -uy;
            ofy = ux;

            //偏移量
            double halfThickness = thickness / 2;
            Point leftWingOffest = new Point(leftWing.X + halfThickness * ofx, leftWing.Y + halfThickness * ofy);
            Point rightWingOffest = new Point(rightWing.X - halfThickness * ofx, rightWing.Y - halfThickness * ofy);

            return new[] { leftWingOffest, rightWingOffest }; 
        }
    }
}
