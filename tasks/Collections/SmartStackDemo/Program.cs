using Norbit.Practice.Collections;

var stack = new SmartStack<int>();
stack.Push(1);
stack.PushRange([2, 3, 4, 5]);

Console.WriteLine($"Вершина: {stack.Peek()}");
Console.WriteLine($"Содержит 3: {stack.Contains(3)}");
Console.WriteLine($"От вершины: {string.Join(", ", stack)}");
Console.WriteLine($"Снято: {stack.Pop()}");
Console.WriteLine($"Элементов: {stack.Count}");
Console.WriteLine($"Ёмкость: {stack.Capacity}");
