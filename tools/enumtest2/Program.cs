using System.Reflection;

// Проверка: есть ли у NotifyIcon событие MouseClick в этой версии .NET.
var t = typeof(System.Windows.Forms.NotifyIcon);
var ev = t.GetEvent("MouseClick");
Console.WriteLine($"NotifyIcon.MouseClick существует: {ev != null}");
if (ev != null)
    Console.WriteLine($"  тип обработчика: {ev.EventHandlerType}");

foreach (var e in t.GetEvents().OrderBy(x => x.Name))
    Console.WriteLine($"event {e.Name}");