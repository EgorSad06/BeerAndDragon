using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>
/// Передающая сторона журналирования в отдельный процесс (МДК.01.04 ПЗ-3, обмен между процессами):
/// аргумент запуска <c>-logSink 127.0.0.1:порт</c>. Каждая строка журнала уходит кадром в TCP-соединение;
/// принимающая сторона — <c>tools/pz03/log_sink.py</c>. Контракт обмена — <c>docs/pz03/protocol.md</c>, раздел 2.
/// </summary>
/// <remarks>
/// <para>Кадр: 4 байта длины тела (беззнаковое, старший байт первым) и тело — строка UTF-8.
/// Тело длиннее <see cref="MaxFrame"/> байт обрезается до предела (по границе символа) с пометкой «…».</para>
/// <para>Закрытие: при выходе из игры передающая сторона закрывает поток на запись (FIN) и сокет —
/// приёмник получает конец потока между кадрами. Если приёмник закрыл соединение, очередная запись завершается
/// ошибкой (разрыв): передача выключается, в файл журнала пишется одно предупреждение, игра продолжается
/// (журнал — вспомогательная функция, ERR-06).</para>
/// <para>Таймаут записи <see cref="SendTimeoutMs"/>: если приёмник перестал читать, игра не зависает дольше этого
/// времени; после таймаута состояние потока неизвестно (кадр мог уйти частично), поэтому передача выключается,
/// повтора нет — повтор мог бы продублировать или разорвать кадр.</para>
/// <para>Владение: сокет принадлежит этому классу; запись — из любого потока под блокировкой.</para>
/// </remarks>
public static class LogSinkClient
{
    public const int MaxFrame = 64 * 1024;
    public const int SendTimeoutMs = 500;

    private static readonly object gate = new object();
    private static Socket socket;

    /// <summary>Соединение установлено и передача включена.</summary>
    public static bool Connected { get { lock (gate) return socket != null; } }
    /// <summary>Отправлено кадров.</summary>
    public static long FramesSent { get; private set; }
    /// <summary>Причина выключения передачи (null — не выключалась).</summary>
    public static string LastError { get; private set; }

    /// <summary>Подключиться, если задан <c>-logSink</c>. Ошибка подключения — предупреждение, игра продолжается.</summary>
    public static void ConnectIfRequested(string[] args)
    {
        string value = GameLog.ArgValue(args, "-logSink");
        if (value == null) return;
        if (!TryParseEndpoint(value, out IPEndPoint ep))
        {
            GameLog.Warn("LogSink", $"-logSink {value} -- ожидается адрес:порт, например 127.0.0.1:5055");
            return;
        }
        var s = new Socket(ep.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true, SendTimeout = SendTimeoutMs };
        try
        {
            s.Connect(ep);
        }
        catch (SocketException e)
        {
            s.Dispose();
            GameLog.Warn("LogSink", $"нет приёмника на {ep}: {e.SocketErrorCode} -- журнал только в файл");
            return;
        }
        lock (gate) socket = s;
        GameLog.Info("LogSink", $"журнал дублируется в {ep} (локальный порт {((IPEndPoint)s.LocalEndPoint).Port})");
    }

    /// <summary>Отправить строку журнала кадром (вызывается из обработчика журнала, любой поток).</summary>
    public static void Forward(string line)
    {
        lock (gate)
        {
            if (socket == null || line == null) return;
            byte[] frame = Encode(line);
            try
            {
                int sent = 0;
                while (sent < frame.Length) sent += socket.Send(frame, sent, frame.Length - sent, SocketFlags.None);
                FramesSent++;
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException)
            {
                string reason = e is SocketException se ? se.SocketErrorCode.ToString() : e.GetType().Name;
                Drop(reason);
            }
        }
    }

    /// <summary>Штатное закрытие: конец потока (FIN), затем закрытие сокета.</summary>
    public static void Close()
    {
        lock (gate)
        {
            if (socket == null) return;
            try { socket.Shutdown(SocketShutdown.Send); }
            catch (SocketException) { }   // приёмник уже закрыл соединение -- закрываем свой конец всё равно
            socket.Dispose();
            socket = null;
        }
    }

    private static void Drop(string reason)
    {
        LastError = reason;
        socket.Dispose();
        socket = null;
        // предупреждение уйдёт в файл журнала; передача уже выключена, поэтому рекурсии нет
        UnityEngine.Debug.LogWarning($"[WARN][LogSink] передача журнала выключена после {FramesSent} кадров: {reason}");
    }

    /// <summary>Кадр: длина (4 байта, старший первым) + тело UTF-8, не длиннее <see cref="MaxFrame"/>.</summary>
    public static byte[] Encode(string line)
    {
        byte[] body = Encoding.UTF8.GetBytes(line);
        if (body.Length > MaxFrame)
        {
            byte[] mark = Encoding.UTF8.GetBytes("…");
            int cut = MaxFrame - mark.Length;
            while (cut > 0 && (body[cut] & 0xC0) == 0x80) cut--;   // не резать символ UTF-8 посередине
            var t = new byte[cut + mark.Length];
            Buffer.BlockCopy(body, 0, t, 0, cut);
            Buffer.BlockCopy(mark, 0, t, cut, mark.Length);
            body = t;
        }
        var frame = new byte[4 + body.Length];
        frame[0] = (byte)(body.Length >> 24);
        frame[1] = (byte)(body.Length >> 16);
        frame[2] = (byte)(body.Length >> 8);
        frame[3] = (byte)body.Length;
        Buffer.BlockCopy(body, 0, frame, 4, body.Length);
        return frame;
    }

    public static bool TryParseEndpoint(string value, out IPEndPoint ep)
    {
        ep = null;
        int colon = value.LastIndexOf(':');
        if (colon <= 0) return false;
        if (!IPAddress.TryParse(value.Substring(0, colon), out IPAddress ip)) return false;
        if (!int.TryParse(value.Substring(colon + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int port) || port < 1 || port > 65535) return false;
        ep = new IPEndPoint(ip, port);
        return true;
    }
}
