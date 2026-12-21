using Norbit.Practice.Diamond;

var size = 5;

if (args.Length != 0 &&
    (args.Length != 1 || !int.TryParse(args[0], out size) ||
        size <= 0 || size % 2 == 0))
{
    Console.Error.WriteLine(
        "Укажите положительный нечётный размер.");
    return 1;
}

DiamondPrinter.Print(size);
return 0;
