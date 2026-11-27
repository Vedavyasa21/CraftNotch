using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CraftNotch.Models;

namespace CraftNotch.Controls;

/// <summary>
/// 14x10 pixel-art companion sprite that sits, blinks, walks across the idle
/// island, and naps with floating Zs — matching NotchPixel's crisp pixel pet.
/// </summary>
public class VirtualPetControl : FrameworkElement
{
    private readonly DispatcherTimer _timer;
    private readonly Random _rand = new();
    private PetAction _action = PetAction.Sit;
    private int _frame;
    private int _actionTicks;
    private double _walkProgress = 0.5;
    private int _walkDir = 1;

    private static readonly SolidColorBrush PetBrush = new(Color.FromArgb(240, 246, 248, 251));
    private static readonly SolidColorBrush AccentSleepBrush = new(Color.FromArgb(210, 59, 227, 166));

    // 14 columns x 10 rows per frame ('#' = filled pixel)
    private static readonly string[] CatSit =
    {
        "..#......#....",
        ".###....###...",
        ".##########...",
        ".#.##..##.#...",
        ".##########...",
        "..########....",
        "..########....",
        "..########.#..",
        "..##....##.#..",
        "..##....###..."
    };

    private static readonly string[] CatBlink =
    {
        "..#......#....",
        ".###....###...",
        ".##########...",
        ".##########...",
        ".##########...",
        "..########....",
        "..########....",
        "..########.#..",
        "..##....##.#..",
        "..##....###..."
    };

    private static readonly string[] CatWalk1 =
    {
        "..#......#....",
        ".###....###...",
        ".##########...",
        ".#.##..##.#...",
        ".##########...",
        "..########....",
        "..########....",
        "..########.#..",
        ".##......##...",
        ".#........#..."
    };

    private static readonly string[] CatWalk2 =
    {
        "..#......#....",
        ".###....###...",
        ".##########...",
        ".#.##..##.#...",
        ".##########...",
        "..########....",
        "..########....",
        "..########..#.",
        "...##..##..#..",
        "...#....#....."
    };

    private static readonly string[] CatSleep =
    {
        "..............",
        "..............",
        "..#.....#.....",
        ".###...###....",
        ".#########....",
        ".#########....",
        "..###########.",
        "..###########.",
        "..###########.",
        ".............."
    };

    private static readonly string[] DogSit =
    {
        ".##......##...",
        "###......###..",
        "###.####.###..",
        ".##.#..#.##...",
        "..########....",
        "..###..###....",
        "...######.....",
        "...######.#...",
        "...##..##.....",
        "...##..##....."
    };

    private static readonly string[] DogBlink =
    {
        ".##......##...",
        "###......###..",
        "###.####.###..",
        ".##########...",
        "..########....",
        "..###..###....",
        "...######.....",
        "...######.#...",
        "...##..##.....",
        "...##..##....."
    };

    private static readonly string[] DogWalk1 =
    {
        ".##......##...",
        "###......###..",
        "###.####.###..",
        ".##.#..#.##...",
        "..########....",
        "...######.....",
        "...######.....",
        "...######.#...",
        "..##....##....",
        "..#......#...."
    };

    private static readonly string[] DogWalk2 =
    {
        ".##......##...",
        "###......###..",
        "###.####.###..",
        ".##.#..#.##...",
        "..########....",
        "...######.....",
        "...######.....",
        "...######..#..",
        "....##.##.....",
        "....#...#....."
    };

    private static readonly string[] DogSleep =
    {
        "..............",
        "..............",
        ".##....##.....",
        "####..####....",
        ".#########....",
        "..########....",
        "..###########.",
        "..###########.",
        "..###########.",
        ".............."
    };

    private static readonly string[] BunnySit =
    {
        "...##..##.....",
        "...##..##.....",
        "...##..##.....",
        "..########....",
        "..#.#..#.#....",
        "..########....",
        "..########....",
        ".#########....",
        "..##....##....",
        "..###..###...."
    };

    private static readonly string[] BunnyBlink =
    {
        "...##..##.....",
        "...##..##.....",
        "...##..##.....",
        "..########....",
        "..########....",
        "..########....",
        "..########....",
        ".#########....",
        "..##....##....",
        "..###..###...."
    };

    private static readonly string[] BunnyHop =
    {
        "...##..##.....",
        "...##..##.....",
        "..########....",
        "..#.#..#.#....",
        "..########....",
        "..########....",
        ".#########....",
        ".##......##...",
        "..............",
        ".............."
    };

    private static readonly string[] BunnySleep =
    {
        "..............",
        "..............",
        "..##..##......",
        "...#####......",
        "..########....",
        "..########....",
        ".###########..",
        ".###########..",
        ".###########..",
        ".............."
    };

    public static readonly DependencyProperty KindProperty =
        DependencyProperty.Register(nameof(Kind), typeof(PetKind), typeof(VirtualPetControl),
            new FrameworkPropertyMetadata(PetKind.Cat, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RoamProperty =
        DependencyProperty.Register(nameof(Roam), typeof(bool), typeof(VirtualPetControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public PetKind Kind
    {
        get => (PetKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public bool Roam
    {
        get => (bool)GetValue(RoamProperty);
        set => SetValue(RoamProperty, value);
    }

    public VirtualPetControl()
    {
        Width = 34;
        Height = 22;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _timer.Tick += OnTick;
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _frame++;
        _actionTicks++;

        if (_action == PetAction.Walk && Roam)
        {
            _walkProgress += 0.045 * _walkDir;
            if (_walkProgress >= 1.0)
            {
                _walkProgress = 1.0;
                _walkDir = -1;
            }
            else if (_walkProgress <= 0.0)
            {
                _walkProgress = 0.0;
                _walkDir = 1;
            }
        }

        if (_actionTicks > 18)
        {
            _actionTicks = 0;
            int r = _rand.Next(10);
            _action = r < 4 ? PetAction.Sit : r < 7 ? PetAction.Walk : r < 9 ? PetAction.Look : PetAction.Sleep;
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        bool blink = _action is PetAction.Sit or PetAction.Look && _frame % 11 == 0;
        string[] sprite = (Kind, _action) switch
        {
            (PetKind.Dog, PetAction.Walk) => _frame % 2 == 0 ? DogWalk1 : DogWalk2,
            (PetKind.Dog, PetAction.Sleep) => DogSleep,
            (PetKind.Dog, _) => blink ? DogBlink : DogSit,
            (PetKind.Bunny, PetAction.Walk) => _frame % 2 == 0 ? BunnyHop : BunnySit,
            (PetKind.Bunny, PetAction.Sleep) => BunnySleep,
            (PetKind.Bunny, _) => blink ? BunnyBlink : BunnySit,
            (_, PetAction.Walk) => _frame % 2 == 0 ? CatWalk1 : CatWalk2,
            (_, PetAction.Sleep) => CatSleep,
            _ => blink ? CatBlink : CatSit
        };

        const double px = 2.0;
        double spriteWidth = 14 * px;
        double spriteHeight = 10 * px;
        double maxOffset = Math.Max(0, ActualWidth - spriteWidth - 4);
        double startX = Roam ? 2 + maxOffset * _walkProgress : (ActualWidth - spriteWidth) / 2.0;
        double hopY = Kind == PetKind.Bunny && _action == PetAction.Walk && _frame % 2 == 0 ? -2.0 : 0.0;
        double startY = Math.Max(0, ActualHeight - spriteHeight - 1 + hopY);

        for (int row = 0; row < 10; row++)
        {
            string line = sprite[row];
            for (int col = 0; col < 14; col++)
            {
                if (line[col] != '#') continue;
                int drawCol = _walkDir < 0 ? 13 - col : col;
                dc.DrawRectangle(PetBrush, null, new Rect(startX + drawCol * px, startY + row * px, px, px));
            }
        }

        if (_action == PetAction.Sleep)
        {
            double floatOffset = (_frame % 4) * 1.1;
            var zText = new FormattedText(
                _frame % 2 == 0 ? "z" : "Z",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Cascadia Mono, Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                8.5,
                AccentSleepBrush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(zText, new Point(startX + spriteWidth - 3, Math.Max(0, startY - floatOffset - 2)));
        }
    }
}
