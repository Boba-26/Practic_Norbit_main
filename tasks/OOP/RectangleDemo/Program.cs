using Norbit.Practice.Geometry;

var rectangle = new Rectangle(2m, 3m, 6m, 4m);

var (x, y) = (rectangle.X, rectangle.Y);
var (width, height) = (rectangle.Width, rectangle.Height);
Console.WriteLine($"Верхний левый угол: ({x}, {y})");
Console.WriteLine($"Размер: {width} × {height}");
Console.WriteLine($"Периметр: {rectangle.Perimeter}");
Console.WriteLine($"Площадь: {rectangle.Area}");
