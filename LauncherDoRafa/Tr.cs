using System.Globalization;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace LauncherDoRafa;

/// <summary>
/// Traduções do launcher. A chave é o próprio texto em português (o idioma padrão): T("JOGAR") devolve
/// "PLAY" em inglês. Texto sem tradução aparece em português. O idioma vem das preferências
/// ("" = automático: o do Windows, se for um dos que existem aqui; senão português).
/// </summary>
public static class Tr
{
    public static readonly (string Code, string Name)[] Languages =
        [("pt", "Português (Brasil)"), ("en", "English"), ("es", "Español"), ("ru", "Русский")];

    public static string Lang { get; private set; } = "pt";

    public static CultureInfo Culture => Lang switch
    {
        "en" => CultureInfo.GetCultureInfo("en-US"),
        "es" => CultureInfo.GetCultureInfo("es-ES"),
        "ru" => CultureInfo.GetCultureInfo("ru-RU"),
        _ => CultureInfo.GetCultureInfo("pt-BR"),
    };

    /// <summary>
    /// "" ou desconhecido = automático (idioma do Windows). LAUNCHERDORAFA_LANG (pt, en, es, ru) força um
    /// idioma, para testar e gerar as prévias.
    /// </summary>
    public static void Init(string? setting)
    {
        var forced = Environment.GetEnvironmentVariable("LAUNCHERDORAFA_LANG");
        if (Languages.Any(l => l.Code == forced)) setting = forced;
        Lang = Languages.Any(l => l.Code == setting) ? setting! : Detect();
    }

    public static string Detect()
    {
        var code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Languages.Any(l => l.Code == code) ? code : "pt";
    }

    public static string T(string pt)
    {
        if (Lang == "pt" || !D.TryGetValue(pt, out var t)) return pt;
        return Lang switch { "en" => t.En, "es" => t.Es, "ru" => t.Ru, _ => pt };
    }

    public static string F(string pt, params object?[] args) => string.Format(CultureInfo.InvariantCulture, T(pt), args);

    /// <summary>Traduz os textos escritos no layout (TextBlock, botões, caixas de marcar, dicas).</summary>
    public static void Apply(Control root)
    {
        if (Lang == "pt") return;
        foreach (var node in new[] { root }.Concat(root.GetLogicalDescendants()))
        {
            if (node is TextBlock { Inlines.Count: > 0 } withRuns)
            {
                foreach (var run in withRuns.Inlines.OfType<Avalonia.Controls.Documents.Run>())
                    if (run.Text is { Length: > 0 } r) run.Text = T(r);
            }
            else if (node is TextBlock tb && tb.Text is { Length: > 0 } text) tb.Text = T(text);
            if (node is ContentControl cc && cc.Content is string content) cc.Content = T(content);
            if (node is Control c && ToolTip.GetTip(c) is string tip) ToolTip.SetTip(c, T(tip));
        }
    }

    private static readonly Dictionary<string, (string En, string Es, string Ru)> D = new()
    {
        // ---- barra de cima e tela principal
        ["Atalhos na área de trabalho e no Menu Iniciar"] = ("Desktop and Start menu shortcuts", "Accesos directos en el escritorio y el menú Inicio", "Ярлыки на рабочем столе и в меню «Пуск»"),
        ["Configurações do Victory (as mesmas do F1)"] = ("Victory settings (the same as F1)", "Ajustes de Victory (los mismos de F1)", "Настройки Victory (те же, что по F1)"),
        ["Idioma"] = ("Language", "Idioma", "Язык"),
        ["Automático (idioma do PC)"] = ("Automatic (PC language)", "Automático (idioma del PC)", "Автоматически (язык ПК)"),
        ["IDIOMA"] = ("LANGUAGE", "IDIOMA", "ЯЗЫК"),
        ["agora: {0}"] = ("now: {0}", "ahora: {0}", "сейчас: {0}"),
        ["Minimizar"] = ("Minimize", "Minimizar", "Свернуть"),
        ["Fechar"] = ("Close", "Cerrar", "Закрыть"),
        ["Sempre na última versão."] = ("Always on the latest version.", "Siempre en la última versión.", "Всегда последняя версия."),
        ["No jogo, F1 abre o menu. Ou configure já aqui:"] = ("In game, F1 opens the menu. Or set it up right here:", "En el juego, F1 abre el menú. O configúralo aquí:", "В игре F1 открывает меню. Или настройте здесь:"),
        ["Abre as mesmas opções do F1 (também na engrenagem lá em cima)"] = ("Opens the same options as F1 (also on the gear up top)", "Abre las mismas opciones de F1 (también en el engranaje de arriba)", "Открывает те же настройки, что и F1 (также шестерёнка вверху)"),
        ["CONFIGURAR"] = ("SETTINGS", "AJUSTES", "НАСТРОИТЬ"),
        ["INSTALADA"] = ("INSTALLED", "INSTALADA", "УСТАНОВЛЕНА"),
        ["MAIS RECENTE"] = ("LATEST", "MÁS RECIENTE", "ПОСЛЕДНЯЯ"),
        ["PASTA DO JOGO"] = ("GAME FOLDER", "CARPETA DEL JUEGO", "ПАПКА ИГРЫ"),
        ["Nenhuma pasta selecionada"] = ("No folder selected", "Ninguna carpeta seleccionada", "Папка не выбрана"),
        ["ALTERAR"] = ("CHANGE", "CAMBIAR", "ИЗМЕНИТЬ"),
        ["⚠ Não achei o game_scarlett_master.exe nesta pasta. Escolha a pasta do seu build."] =
            ("⚠ game_scarlett_master.exe isn't in this folder. Pick your build's folder.",
             "⚠ No encontré game_scarlett_master.exe en esta carpeta. Elige la carpeta de tu build.",
             "⚠ В этой папке нет game_scarlett_master.exe. Выберите папку вашей сборки."),
        ["Iniciando..."] = ("Starting...", "Iniciando...", "Запуск..."),
        ["AGUARDE"] = ("WAIT", "ESPERA", "ПОДОЖДИТЕ"),
        ["JOGAR"] = ("PLAY", "JUGAR", "ИГРАТЬ"),
        ["ESCOLHER PASTA"] = ("CHOOSE FOLDER", "ELEGIR CARPETA", "ВЫБРАТЬ ПАПКУ"),
        ["TENTAR NOVAMENTE"] = ("TRY AGAIN", "REINTENTAR", "ПОВТОРИТЬ"),
        ["NOVIDADES"] = ("WHAT'S NEW", "NOVEDADES", "ЧТО НОВОГО"),
        ["Conferindo os arquivos e instalando {0}..."] = ("Checking the files and installing {0}...", "Comprobando los archivos e instalando {0}...", "Проверка файлов и установка {0}..."),
        ["Baixando {0}  ·  {1} MB  ·  {2} MB/s"] = ("Downloading {0}  ·  {1} MB  ·  {2} MB/s", "Descargando {0}  ·  {1} MB  ·  {2} MB/s", "Загрузка {0}  ·  {1} МБ  ·  {2} МБ/с"),
        ["NOVIDADES  ·  {0}"] = ("WHAT'S NEW  ·  {0}", "NOVEDADES  ·  {0}", "ЧТО НОВОГО  ·  {0}"),
        ["NOVIDADES  ·  {0}  ·  BACKUP"] = ("WHAT'S NEW  ·  {0}  ·  BACKUP", "NOVEDADES  ·  {0}  ·  COPIA", "ЧТО НОВОГО  ·  {0}  ·  РЕЗЕРВ"),
        ["Carregando notas da versão..."] = ("Loading release notes...", "Cargando notas de la versión...", "Загрузка описания версии..."),
        ["Sem notas para esta versão."] = ("No notes for this version.", "Sin notas para esta versión.", "Для этой версии нет описания."),
        ["Não foi possível carregar as novidades."] = ("Couldn't load what's new.", "No se pudieron cargar las novedades.", "Не удалось загрузить новости."),
        ["Selecione a pasta onde o jogo está instalado"] = ("Select the folder where the game is installed", "Selecciona la carpeta donde está instalado el juego", "Выберите папку, где установлена игра"),

        // ---- estados
        ["Procurando atualizações..."] = ("Checking for updates...", "Buscando actualizaciones...", "Проверка обновлений..."),
        ["Sem conexão com o GitHub. Usando a versão instalada."] = ("No connection to GitHub. Using the installed version.", "Sin conexión con GitHub. Usando la versión instalada.", "Нет связи с GitHub. Используется установленная версия."),
        ["Não foi possível conectar ao GitHub. Verifique sua internet."] = ("Couldn't reach GitHub. Check your internet.", "No se pudo conectar a GitHub. Revisa tu internet.", "Не удалось подключиться к GitHub. Проверьте интернет."),
        ["Tudo certo! Você já está na versão mais recente."] = ("All set! You're on the latest version.", "¡Todo listo! Ya tienes la versión más reciente.", "Всё готово! У вас последняя версия."),
        ["Conferindo se há um Launcher do Rafa mais novo..."] = ("Checking for a newer Launcher do Rafa...", "Buscando un Launcher do Rafa más nuevo...", "Проверка новой версии Launcher do Rafa..."),
        ["Atualizando o launcher para v{0}  ·  {1} de {2} MB"] = ("Updating the launcher to v{0}  ·  {1} of {2} MB", "Actualizando el launcher a v{0}  ·  {1} de {2} MB", "Обновление лаунчера до v{0}  ·  {1} из {2} МБ"),
        ["Launcher atualizado para v{0}. Reabrindo..."] = ("Launcher updated to v{0}. Reopening...", "Launcher actualizado a v{0}. Reabriendo...", "Лаунчер обновлён до v{0}. Перезапуск..."),
        ["Preparando {0}..."] = ("Preparing {0}...", "Preparando {0}...", "Подготовка {0}..."),
        ["Baixando {0}  ·  {1} de {2} MB  ·  {3} MB/s"] = ("Downloading {0}  ·  {1} of {2} MB  ·  {3} MB/s", "Descargando {0}  ·  {1} de {2} MB  ·  {3} MB/s", "Загрузка {0}  ·  {1} из {2} МБ  ·  {3} МБ/с"),
        ["Atualizado para {0}! Pronto para jogar."] = ("Updated to {0}! Ready to play.", "¡Actualizado a {0}! Listo para jugar.", "Обновлено до {0}! Можно играть."),
        ["Erro ao baixar: {0}"] = ("Download error: {0}", "Error al descargar: {0}", "Ошибка загрузки: {0}"),
        ["Essa pasta precisa de permissão de administrador. Confirme no aviso do Windows..."] =
            ("This folder needs administrator permission. Confirm in the Windows prompt...",
             "Esta carpeta necesita permiso de administrador. Confirma en el aviso de Windows...",
             "Для этой папки нужны права администратора. Подтвердите в окне Windows..."),
        ["Sem permissão para gravar na pasta do jogo."] = ("No permission to write to the game folder.", "Sin permiso para escribir en la carpeta del juego.", "Нет прав на запись в папку игры."),
        ["O programa está aberto. Feche-o e clique em tentar novamente."] = ("The program is open. Close it and click try again.", "El programa está abierto. Ciérralo y haz clic en reintentar.", "Программа открыта. Закройте её и нажмите «Повторить»."),
        ["Erro ao atualizar: {0}"] = ("Update error: {0}", "Error al actualizar: {0}", "Ошибка обновления: {0}"),
        ["Copiando {0}..."] = ("Copying {0}...", "Copiando {0}...", "Копирование {0}..."),
        ["Copiando {0} arquivos extras..."] = ("Copying {0} extra files...", "Copiando {0} archivos extra...", "Копирование дополнительных файлов: {0}..."),
        ["Um arquivo está em uso. Feche o programa e clique em tentar novamente."] = ("A file is in use. Close the program and click try again.", "Un archivo está en uso. Cierra el programa y haz clic en reintentar.", "Файл занят. Закройте программу и нажмите «Повторить»."),
        ["Erro ao copiar arquivos extras: {0}"] = ("Error copying extra files: {0}", "Error al copiar archivos extra: {0}", "Ошибка копирования дополнительных файлов: {0}"),
        ["Não encontramos o executável instalado."] = ("The installed executable wasn't found.", "No encontramos el ejecutable instalado.", "Установленный исполняемый файл не найден."),
        ["Iniciando... bom jogo!"] = ("Starting... have fun!", "Iniciando... ¡buen juego!", "Запуск... приятной игры!"),
        ["Não foi possível abrir: {0}"] = ("Couldn't open: {0}", "No se pudo abrir: {0}", "Не удалось открыть: {0}"),
        ["Selecione a pasta onde o Victory deve ficar para começar."] = ("Select the folder where Victory should go to get started.", "Selecciona la carpeta donde debe ir Victory para empezar.", "Выберите папку для Victory, чтобы начать."),
        ["Victory pronto. Falta só apontar a pasta com o seu dump do jogo."] = ("Victory is ready. Just point to the folder with your game dump.", "Victory listo. Solo falta indicar la carpeta con tu dump del juego.", "Victory готов. Осталось указать папку с вашим дампом игры."),

        // ---- configurações
        ["CONFIGURAÇÕES DO VICTORY"] = ("VICTORY SETTINGS", "AJUSTES DE VICTORY", "НАСТРОЙКИ VICTORY"),
        ["São as mesmas opções do menu F1. Cada mudança já fica salva e vale quando você clicar em JOGAR. No jogo: F1 abre o menu completo, F3 mostra o painel de estatísticas."] =
            ("These are the same options as the F1 menu. Every change is saved right away and applies when you click PLAY. In game: F1 opens the full menu, F3 shows the stats panel.",
             "Son las mismas opciones del menú F1. Cada cambio se guarda al instante y se aplica al hacer clic en JUGAR. En el juego: F1 abre el menú completo, F3 muestra el panel de estadísticas.",
             "Это те же настройки, что и в меню F1. Каждое изменение сохраняется сразу и применяется при нажатии «Играть». В игре: F1 открывает полное меню, F3 — панель статистики."),
        ["PADRÃO DO VICTORY"] = ("VICTORY DEFAULTS", "VALORES DE VICTORY", "ПО УМОЛЧАНИЮ"),
        ["Apaga o victory-settings.txt e volta tudo ao padrão (inclusive as opções avançadas do F1)"] =
            ("Deletes victory-settings.txt and resets everything (including F1's advanced options)",
             "Borra victory-settings.txt y vuelve todo a los valores de fábrica (incluidas las opciones avanzadas de F1)",
             "Удаляет victory-settings.txt и сбрасывает всё (включая расширенные настройки F1)"),
        ["TECLAS E MOUSE"] = ("KEYS AND MOUSE", "TECLAS Y RATÓN", "КЛАВИШИ И МЫШЬ"),
        ["Escolher as teclas do mouse e teclado do Victory"] = ("Choose Victory's mouse and keyboard keys", "Elegir las teclas de ratón y teclado de Victory", "Выбрать клавиши мыши и клавиатуры Victory"),
        ["PRONTO"] = ("DONE", "LISTO", "ГОТОВО"),
        ["✓ Salvo, vale no JOGAR"] = ("✓ Saved, applies on PLAY", "✓ Guardado, vale al JUGAR", "✓ Сохранено, при запуске"),
        ["Não deu para salvar: {0}"] = ("Couldn't save: {0}", "No se pudo guardar: {0}", "Не удалось сохранить: {0}"),
        ["Tudo de volta ao padrão do Victory."] = ("Everything is back to Victory's defaults.", "Todo volvió a los valores de Victory.", "Всё сброшено к настройкам Victory."),
        ["Não deu para restaurar: {0}"] = ("Couldn't restore: {0}", "No se pudo restaurar: {0}", "Не удалось восстановить: {0}"),

        // opções (VictorySettings)
        ["Qualidade do upscaling da NVIDIA. OFF usa o do próprio jogo."] = ("NVIDIA upscaling quality. OFF uses the game's own.", "Calidad del escalado de NVIDIA. OFF usa el del propio juego.", "Качество апскейла NVIDIA. «Выкл.» — встроенный в игру."),
        ["DLAA (nativo)"] = ("DLAA (native)", "DLAA (nativo)", "DLAA (натив)"),
        ["Desligado"] = ("Off", "Desactivado", "Выкл."),
        ["Desligada"] = ("Off", "Desactivada", "Выкл."),
        ["Ligado"] = ("On", "Activado", "Вкл."),
        ["Geração de quadros"] = ("Frame generation", "Generación de fotogramas", "Генерация кадров"),
        ["Acima de 2x precisa de RTX 50. RTX 20/30 e outras: no máximo 2x (FSR 3)."] = ("Above 2x needs an RTX 50. RTX 20/30 and others: 2x at most (FSR 3).", "Más de 2x requiere RTX 50. RTX 20/30 y otras: 2x como máximo (FSR 3).", "Больше 2x — только RTX 50. RTX 20/30 и другие: максимум 2x (FSR 3)."),
        ["6x (máximo)"] = ("6x (max)", "6x (máximo)", "6x (максимум)"),
        ["Tipo de geração de quadros"] = ("Frame generation type", "Tipo de generación de fotogramas", "Тип генерации кадров"),
        ["AUTO: DLSS se a placa tiver, senão FSR 3."] = ("AUTO: DLSS if the card has it, otherwise FSR 3.", "AUTO: DLSS si la tarjeta lo tiene, si no FSR 3.", "АВТО: DLSS, если есть у видеокарты, иначе FSR 3."),
        ["Automático"] = ("Automatic", "Automático", "Автоматически"),
        ["FSR 3 (placas antigas)"] = ("FSR 3 (older cards)", "FSR 3 (tarjetas antiguas)", "FSR 3 (старые видеокарты)"),
        ["Limite de FPS"] = ("FPS limit", "Límite de FPS", "Ограничение FPS"),
        ["30 é o limite original do jogo."] = ("30 is the game's original limit.", "30 es el límite original del juego.", "30 — исходное ограничение игры."),
        ["Sem limite"] = ("Unlimited", "Sin límite", "Без ограничения"),
        ["30 (do jogo)"] = ("30 (game's)", "30 (del juego)", "30 (игровое)"),
        ["Perfil de console"] = ("Console profile", "Perfil de consola", "Профиль консоли"),
        ["Series S é mais leve e mais suave na imagem."] = ("Series S is lighter and softer looking.", "Series S es más ligero y de imagen más suave.", "Series S легче и с более мягкой картинкой."),
        ["Series S (mais rápido)"] = ("Series S (faster)", "Series S (más rápido)", "Series S (быстрее)"),
        ["Resolução (Series X)"] = ("Resolution (Series X)", "Resolución (Series X)", "Разрешение (Series X)"),
        ["Tamanho da imagem no perfil Series X."] = ("Picture size in the Series X profile.", "Tamaño de la imagen en el perfil Series X.", "Размер картинки в профиле Series X."),
        ["Resolução (Series S)"] = ("Resolution (Series S)", "Resolución (Series S)", "Разрешение (Series S)"),
        ["Fora de 720 precisa de DLSS ligado."] = ("Anything other than 720 needs DLSS on.", "Fuera de 720 necesita DLSS activado.", "Кроме 720 — только с включённым DLSS."),
        ["1280x720 (do jogo)"] = ("1280x720 (game's)", "1280x720 (del juego)", "1280x720 (игровое)"),
        ["640x360 (mais rápido)"] = ("640x360 (fastest)", "640x360 (más rápido)", "640x360 (быстрее всего)"),
        ["Tamanho da janela"] = ("Window size", "Tamaño de la ventana", "Размер окна"),
        ["Limite da janela do jogo. Não muda a resolução em que ele renderiza."] = ("Limit for the game window. Doesn't change the render resolution.", "Límite de la ventana del juego. No cambia la resolución de render.", "Предел размера окна игры. Не меняет разрешение рендера."),
        ["Automático (cabe na tela)"] = ("Auto (fits the screen)", "Auto (según la pantalla)", "Авто (по экрану)"),
        ["Tela cheia (sem borda)"] = ("Fullscreen (borderless)", "Pantalla completa (sin bordes)", "Полный экран (без рамки)"),
        ["Prender o mouse na janela"] = ("Lock the mouse to the window", "Atrapar el ratón en la ventana", "Удерживать мышь в окне"),
        ["Mouse e teclado"] = ("Mouse and keyboard", "Ratón y teclado", "Мышь и клавиатура"),
        ["Teclas e sensibilidade no bindings.ini (na mesma pasta das configurações)."] = ("Keys and sensitivity in bindings.ini (same folder as the settings).", "Teclas y sensibilidad en bindings.ini (en la misma carpeta de los ajustes).", "Клавиши и чувствительность в bindings.ini (в папке настроек)."),
        ["FPS no topo da tela"] = ("FPS at the top of the screen", "FPS arriba de la pantalla", "FPS вверху экрана"),
        ["Painel de estatísticas (F3)"] = ("Stats panel (F3)", "Panel de estadísticas (F3)", "Панель статистики (F3)"),
        ["Também abre e fecha com F3 no jogo."] = ("Also toggles with F3 in game.", "También se abre y cierra con F3 en el juego.", "Также переключается клавишей F3 в игре."),
        ["Teclado em inglês"] = ("English keyboard", "Teclado en inglés", "Английская раскладка"),
        ["MFG Unlocker (mod, RTX 20/30)"] = ("MFG Unlocker (mod, RTX 20/30)", "MFG Unlocker (mod, RTX 20/30)", "MFG Unlocker (мод, RTX 20/30)"),
        ["Mod de terceiros, não suportado pela NVIDIA. Se o jogo falhar, desligue."] = ("Third-party mod, not supported by NVIDIA. If the game fails, turn it off.", "Mod de terceros, sin soporte de NVIDIA. Si el juego falla, desactívalo.", "Сторонний мод, NVIDIA не поддерживает. Если игра сбоит, выключите."),

        // ---- teclas e mouse
        ["Clique numa tecla e aperte a nova (ou clique com o mouse). + adiciona mais uma tecla para o mesmo botão. Cada mudança já fica salva e vale ao clicar em JOGAR."] =
            ("Click a key and press the new one (or click with the mouse). + adds another key for the same button. Every change is saved right away and applies when you click PLAY.",
             "Haz clic en una tecla y pulsa la nueva (o haz clic con el ratón). + añade otra tecla para el mismo botón. Cada cambio se guarda al instante y se aplica al hacer clic en JUGAR.",
             "Нажмите на клавишу и затем новую клавишу (или кнопку мыши). «+» добавляет ещё одну клавишу для той же кнопки. Изменения сохраняются сразу и применяются при нажатии «Играть»."),
        ["O mouse e teclado está desligado: as teclas só valem com ele ligado."] = ("Mouse and keyboard is off: the keys only work with it on.", "El ratón y teclado está desactivado: las teclas solo funcionan con él activado.", "Мышь и клавиатура выключены: клавиши работают, только если их включить."),
        ["LIGAR"] = ("TURN ON", "ACTIVAR", "ВКЛЮЧИТЬ"),
        ["Volta as teclas e a sensibilidade para as que vêm com o Victory"] = ("Resets keys and sensitivity to Victory's defaults", "Vuelve las teclas y la sensibilidad a las de Victory", "Сбрасывает клавиши и чувствительность к настройкам Victory"),
        ["Sensibilidade do mouse"] = ("Mouse sensitivity", "Sensibilidad del ratón", "Чувствительность мыши"),
        ["Quanto a câmera gira por movimento do mouse. Padrão: 0,135."] = ("How much the camera turns per mouse movement. Default: 0.135.", "Cuánto gira la cámara por movimiento del ratón. Por defecto: 0,135.", "Насколько поворачивается камера при движении мыши. По умолчанию: 0,135."),
        ["Adicionar mais uma tecla"] = ("Add another key", "Añadir otra tecla", "Добавить ещё клавишу"),
        ["Tirar as teclas deste botão"] = ("Remove this button's keys", "Quitar las teclas de este botón", "Убрать клавиши этой кнопки"),
        ["aperte uma tecla…"] = ("press a key…", "pulsa una tecla…", "нажмите клавишу…"),
        ["Aperte uma tecla ou clique com o mouse"] = ("Press a key or click with the mouse", "Pulsa una tecla o haz clic con el ratón", "Нажмите клавишу или кнопку мыши"),
        ["{0} · clique para trocar"] = ("{0} · click to change", "{0} · haz clic para cambiar", "{0} · нажмите, чтобы сменить"),
        ["Aperte a tecla (ou clique com o mouse) para esse botão."] = ("Press the key (or click with the mouse) for this button.", "Pulsa la tecla (o haz clic con el ratón) para este botón.", "Нажмите клавишу (или кнопку мыши) для этой кнопки."),
        ["Essa tecla o Victory não usa. Tente outra."] = ("Victory doesn't use that key. Try another.", "Victory no usa esa tecla. Prueba otra.", "Victory не использует эту клавишу. Попробуйте другую."),
        ["Salvo. Atenção: {0} também está em {1}."] = ("Saved. Heads up: {0} is also on {1}.", "Guardado. Ojo: {0} también está en {1}.", "Сохранено. Внимание: {0} также назначена на {1}."),
        ["✓ Salvo. Vale quando você clicar em JOGAR."] = ("✓ Saved. Applies when you click PLAY.", "✓ Guardado. Se aplica al hacer clic en JUGAR.", "✓ Сохранено. Применится при нажатии «Играть»."),
        ["Teclas de volta ao padrão do Victory."] = ("Keys are back to Victory's defaults.", "Teclas de vuelta a las de Victory.", "Клавиши сброшены к настройкам Victory."),
        ["✓ Mouse e teclado ligado."] = ("✓ Mouse and keyboard on.", "✓ Ratón y teclado activado.", "✓ Мышь и клавиатура включены."),
        ["Não deu para ligar: {0}"] = ("Couldn't turn it on: {0}", "No se pudo activar: {0}", "Не удалось включить: {0}"),
        // ações e grupos (Bindings)
        ["Movimento (analógico esquerdo)"] = ("Movement (left stick)", "Movimiento (stick izquierdo)", "Движение (левый стик)"),
        ["Gatilhos e ombros"] = ("Triggers and bumpers", "Gatillos y botones superiores", "Триггеры и бамперы"),
        ["Botões"] = ("Buttons", "Botones", "Кнопки"),
        ["Direcional"] = ("D-pad", "Cruceta", "Крестовина"),
        ["Andar para frente"] = ("Move forward", "Avanzar", "Вперёд"),
        ["Andar para trás"] = ("Move back", "Retroceder", "Назад"),
        ["Andar para a esquerda"] = ("Move left", "Moverse a la izquierda", "Влево"),
        ["Andar para a direita"] = ("Move right", "Moverse a la derecha", "Вправо"),
        ["Gatilho direito (RT)"] = ("Right trigger (RT)", "Gatillo derecho (RT)", "Правый триггер (RT)"),
        ["Gatilho esquerdo (LT)"] = ("Left trigger (LT)", "Gatillo izquierdo (LT)", "Левый триггер (LT)"),
        ["Ombro direito (RB)"] = ("Right bumper (RB)", "Botón superior derecho (RB)", "Правый бампер (RB)"),
        ["Ombro esquerdo (LB)"] = ("Left bumper (LB)", "Botón superior izquierdo (LB)", "Левый бампер (LB)"),
        ["Botão A"] = ("A button", "Botón A", "Кнопка A"),
        ["Botão B"] = ("B button", "Botón B", "Кнопка B"),
        ["Botão X"] = ("X button", "Botón X", "Кнопка X"),
        ["Botão Y"] = ("Y button", "Botón Y", "Кнопка Y"),
        ["Apertar analógico esquerdo (LS)"] = ("Left stick click (LS)", "Pulsar stick izquierdo (LS)", "Нажатие левого стика (LS)"),
        ["Apertar analógico direito (RS)"] = ("Right stick click (RS)", "Pulsar stick derecho (RS)", "Нажатие правого стика (RS)"),
        ["Direcional para cima"] = ("D-pad up", "Cruceta arriba", "Крестовина вверх"),
        ["Direcional para baixo"] = ("D-pad down", "Cruceta abajo", "Крестовина вниз"),
        ["Direcional para a esquerda"] = ("D-pad left", "Cruceta izquierda", "Крестовина влево"),
        ["Direcional para a direita"] = ("D-pad right", "Cruceta derecha", "Крестовина вправо"),
        // nomes de teclas
        ["Clique esquerdo"] = ("Left click", "Clic izquierdo", "Левая кнопка"),
        ["Clique direito"] = ("Right click", "Clic derecho", "Правая кнопка"),
        ["Clique do meio"] = ("Middle click", "Clic central", "Средняя кнопка"),
        ["Mouse lateral 1"] = ("Mouse side 1", "Ratón lateral 1", "Боковая кнопка 1"),
        ["Mouse lateral 2"] = ("Mouse side 2", "Ratón lateral 2", "Боковая кнопка 2"),
        ["Espaço"] = ("Space", "Espacio", "Пробел"),
        ["Shift esquerdo"] = ("Left Shift", "Shift izquierdo", "Левый Shift"),
        ["Shift direito"] = ("Right Shift", "Shift derecho", "Правый Shift"),
        ["Ctrl esquerdo"] = ("Left Ctrl", "Ctrl izquierdo", "Левый Ctrl"),
        ["Ctrl direito"] = ("Right Ctrl", "Ctrl derecho", "Правый Ctrl"),
        ["Alt esquerdo"] = ("Left Alt", "Alt izquierdo", "Левый Alt"),
        ["Alt direito"] = ("Right Alt", "Alt derecho", "Правый Alt"),

        // ---- atalhos
        ["ATALHOS DO LAUNCHER"] = ("LAUNCHER SHORTCUTS", "ACCESOS DIRECTOS", "ЯРЛЫКИ ЛАУНЧЕРА"),
        ["Para abrir o Launcher do Rafa sem procurar o arquivo. Dá para mudar depois no botão de atalhos, lá em cima."] =
            ("To open Launcher do Rafa without hunting for the file. You can change this later with the shortcuts button up top.",
             "Para abrir Launcher do Rafa sin buscar el archivo. Puedes cambiarlo después con el botón de accesos directos de arriba.",
             "Чтобы открывать Launcher do Rafa, не ища файл. Потом можно изменить кнопкой ярлыков вверху."),
        ["Atalho na área de trabalho"] = ("Desktop shortcut", "Acceso directo en el escritorio", "Ярлык на рабочем столе"),
        ["Atalho no Menu Iniciar (aparece ao apertar o botão do Windows)"] = ("Start menu shortcut (shows up when you press the Windows key)", "Acceso directo en el menú Inicio (aparece al pulsar la tecla de Windows)", "Ярлык в меню «Пуск» (появится по клавише Windows)"),
        ["AGORA NÃO"] = ("NOT NOW", "AHORA NO", "НЕ СЕЙЧАС"),
        ["SALVAR"] = ("SAVE", "GUARDAR", "СОХРАНИТЬ"),
        ["FECHAR"] = ("CLOSE", "CERRAR", "ЗАКРЫТЬ"),
        ["Não deu para criar o atalho: {0}"] = ("Couldn't create the shortcut: {0}", "No se pudo crear el acceso directo: {0}", "Не удалось создать ярлык: {0}"),

        // ---- pré-compilar shaders
        ["Shaders não pré-compilados"] = ("Shaders not precompiled", "Shaders sin precompilar", "Шейдеры не скомпилированы"),
        ["PRÉ-COMPILAR"] = ("PRECOMPILE", "PRECOMPILAR", "КОМПИЛИРОВАТЬ"),
        ["Prepara os shaders antes de jogar, para o jogo não travar montando eles durante a partida"] =
            ("Prepares the shaders before you play, so the game doesn't stutter building them mid-game",
             "Prepara los shaders antes de jugar, para que el juego no se trabe creándolos durante la partida",
             "Готовит шейдеры заранее, чтобы игра не подвисала, собирая их во время партии"),
        ["PRÉ-COMPILAR SHADERS"] = ("PRECOMPILE SHADERS", "PRECOMPILAR SHADERS", "КОМПИЛЯЦИЯ ШЕЙДЕРОВ"),
        ["Traduz todos os shaders do jogo e monta os pipelines das partidas anteriores, para o jogo não parar para fazer isso enquanto você joga. Pode demorar bastante (depende mais do processador). Se parar no meio, o que já foi feito fica guardado e a próxima vez continua dali. Uma versão nova do Victory ou do driver de vídeo pode pedir de novo."] =
            ("Translates every shader in the game and builds the pipelines from earlier sessions, so the game doesn't stop to do it while you play. It can take a long time (mostly depends on the CPU). If stopped halfway, what's done is kept and the next run picks up from there. A new Victory version or graphics driver may need it again.",
             "Traduce todos los shaders del juego y crea los pipelines de partidas anteriores, para que el juego no se detenga a hacerlo mientras juegas. Puede tardar bastante (depende sobre todo del procesador). Si se detiene a mitad, lo hecho se guarda y la próxima vez sigue desde ahí. Una versión nueva de Victory o del driver de video puede pedirlo otra vez.",
             "Переводит все шейдеры игры и собирает пайплайны прошлых сессий, чтобы игра не останавливалась на это во время игры. Может занять много времени (зависит в основном от процессора). Если остановить, сделанное сохранится и в следующий раз продолжится с того же места. Новая версия Victory или видеодрайвера может потребовать повторить."),
        ["COMEÇAR"] = ("START", "EMPEZAR", "НАЧАТЬ"),
        ["Pré-compilando shaders · etapa {0} de 3 · {1}%"] = ("Precompiling shaders · step {0} of 3 · {1}%", "Precompilando shaders · paso {0} de 3 · {1}%", "Компиляция шейдеров · этап {0} из 3 · {1}%"),
        ["Pré-compilando shaders · etapa {0} de 3"] = ("Precompiling shaders · step {0} of 3", "Precompilando shaders · paso {0} de 3", "Компиляция шейдеров · этап {0} из 3"),
        ["VER"] = ("VIEW", "VER", "ОТКРЫТЬ"),
        ["Shaders pré-compilados ✓"] = ("Shaders precompiled ✓", "Shaders precompilados ✓", "Шейдеры скомпилированы ✓"),
        ["REFAZER"] = ("REDO", "REHACER", "ПОВТОРИТЬ"),
        ["Victory novo: vale pré-compilar de novo"] = ("New Victory: worth precompiling again", "Victory nuevo: conviene precompilar otra vez", "Новый Victory: стоит скомпилировать снова"),
        ["1. Traduzir os shaders do jogo"] = ("1. Translate the game's shaders", "1. Traducir los shaders del juego", "1. Перевод шейдеров игры"),
        ["2. Montar os pipelines das partidas anteriores"] = ("2. Build the pipelines from earlier sessions", "2. Crear los pipelines de partidas anteriores", "2. Сборка пайплайнов прошлых сессий"),
        ["3. Guardar na biblioteca de pipelines"] = ("3. Store them in the pipeline library", "3. Guardar en la biblioteca de pipelines", "3. Сохранение в библиотеку пайплайнов"),
        ["Última vez: {0} ({1})."] = ("Last time: {0} ({1}).", "Última vez: {0} ({1}).", "Последний раз: {0} ({1})."),
        ["Primeiro o Victory precisa estar instalado na pasta do jogo (a com o game_scarlett_master.exe)."] =
            ("Victory has to be installed in the game folder first (the one with game_scarlett_master.exe).",
             "Primero Victory tiene que estar instalado en la carpeta del juego (la que tiene game_scarlett_master.exe).",
             "Сначала Victory должен быть установлен в папку игры (где лежит game_scarlett_master.exe)."),
        ["PARAR"] = ("STOP", "DETENER", "ОСТАНОВИТЬ"),
        ["ESCONDER"] = ("HIDE", "OCULTAR", "СКРЫТЬ"),
        ["Esconde esta janela; a pré-compilação continua"] = ("Hides this window; precompiling keeps going", "Oculta esta ventana; la precompilación sigue", "Скрывает окно; компиляция продолжится"),
        ["Parando..."] = ("Stopping...", "Deteniendo...", "Остановка..."),
        ["Pode demorar. Dá para esconder esta janela; só não dá para jogar até terminar."] =
            ("This can take a while. You can hide this window; you just can't play until it's done.",
             "Puede tardar. Puedes ocultar esta ventana; solo no se puede jugar hasta que termine.",
             "Это может занять время. Окно можно скрыть; играть можно будет после завершения."),
        ["✓ Pronto em {0} min. Agora é só jogar."] = ("✓ Done in {0} min. Now just play.", "✓ Listo en {0} min. Ahora a jugar.", "✓ Готово за {0} мин. Можно играть."),
        ["Parado. O que já foi feito fica guardado: da próxima vez continua dali."] =
            ("Stopped. What's done is kept: next time it picks up from there.",
             "Detenido. Lo hecho se guarda: la próxima vez sigue desde ahí.",
             "Остановлено. Сделанное сохранено: в следующий раз продолжится с того же места."),
        ["O Victory parou com este aviso:"] = ("Victory stopped with this message:", "Victory se detuvo con este aviso:", "Victory остановился с сообщением:"),
        ["✓ {0} shaders"] = ("✓ {0} shaders", "✓ {0} shaders", "✓ шейдеров: {0}"),
        ["✓ feito"] = ("✓ done", "✓ hecho", "✓ готово"),
        ["{0} de {1}"] = ("{0} of {1}", "{0} de {1}", "{0} из {1}"),
        ["{0} shaders (uns {1} no total)"] = ("{0} shaders (about {1} in total)", "{0} shaders (unos {1} en total)", "шейдеров: {0} (всего около {1})"),
        ["{0} shaders"] = ("{0} shaders", "{0} shaders", "шейдеров: {0}"),
        ["começando..."] = ("starting...", "empezando...", "начало..."),
        ["aguardando"] = ("waiting", "en espera", "ожидание"),
        // ---- segundo plano
        ["Abrir o launcher"] = ("Open the launcher", "Abrir el launcher", "Открыть лаунчер"),
        ["Parar e sair"] = ("Stop and quit", "Detener y salir", "Остановить и выйти"),
        // ---- estrelas e introdução
        ["Curtiu? Dê uma estrela no GitHub"] = ("Like it? Give it a star on GitHub", "¿Te gusta? Dale una estrella en GitHub", "Нравится? Поставьте звезду на GitHub"),
        ["NÃO MOSTRAR MAIS"] = ("DON'T SHOW AGAIN", "NO MOSTRAR MÁS", "БОЛЬШЕ НЕ ПОКАЗЫВАТЬ"),
        ["Abre direto, sem a introdução"] = ("Opens straight away, without the intro", "Abre directo, sin la introducción", "Открывать сразу, без заставки"),
        // ---- alinhamento NVIDIA / AMD
        ["nada anotado ainda"] = ("nothing noted yet", "nada anotado aún", "пока ничего нет"),
        ["No RAZDA4A XEN as teclas são fixas (ele não tem arquivo de teclas). A sensibilidade do mouse e o eixo Y ficam em CONFIGURAR. O controle funciona junto com o teclado."] =
            ("In RAZDA4A XEN the keys are fixed (it has no key file). Mouse sensitivity and the Y axis are in SETTINGS. A controller works alongside the keyboard.",
             "En RAZDA4A XEN las teclas son fijas (no tiene archivo de teclas). La sensibilidad del ratón y el eje Y están en AJUSTES. El mando funciona junto con el teclado.",
             "В RAZDA4A XEN клавиши фиксированные (файла клавиш нет). Чувствительность мыши и ось Y — в «Настроить». Геймпад работает вместе с клавиатурой."),
        ["Andar"] = ("Move", "Moverse", "Ходьба"),
        ["Câmera (analógico direito)"] = ("Camera (right stick)", "Cámara (stick derecho)", "Камера (правый стик)"),
        ["F2 ou ~ liga e desliga o mouse na câmera"] = ("F2 or ~ toggles mouse look", "F2 o ~ activa y desactiva el ratón en la cámara", "F2 или ~ включает мышь для камеры"),
        ["Mouse"] = ("Mouse", "Ratón", "Мышь"),
        ["Cobertura / freio de mão"] = ("Cover / handbrake", "Cobertura / freno de mano", "Укрытие / ручник"),
        ["Roda de armas"] = ("Weapon wheel", "Rueda de armas", "Колесо оружия"),
        ["Correr / confirmar"] = ("Sprint / confirm", "Correr / confirmar", "Бег / подтвердить"),
        ["Recarregar / voltar"] = ("Reload / back", "Recargar / volver", "Перезарядка / назад"),
        ["Pular / escalar"] = ("Jump / climb", "Saltar / trepar", "Прыжок / подъём"),
        ["Entrar e sair do veículo"] = ("Enter and exit vehicles", "Entrar y salir del vehículo", "Сесть и выйти из машины"),
        ["Agachar / buzina"] = ("Crouch / horn", "Agacharse / claxon", "Присесть / гудок"),
        ["Olhar para trás"] = ("Look behind", "Mirar atrás", "Смотреть назад"),
        ["Pausa / mapa"] = ("Pause / map", "Pausa / mapa", "Пауза / карта"),
        ["Câmera"] = ("Camera", "Cámara", "Камера"),
        ["Celular"] = ("Phone", "Teléfono", "Телефон"),
        ["Minimapa"] = ("Minimap", "Minimapa", "Мини-карта"),
        ["Interagir"] = ("Interact", "Interactuar", "Взаимодействие"),
        ["Quanto a câmera gira com o mouse. 1,0 é o padrão do XEN."] = ("How much the camera turns with the mouse. 1.0 is the XEN default.", "Cuánto gira la cámara con el ratón. 1,0 es el valor de XEN.", "Насколько камера поворачивается мышью. 1,0 — по умолчанию в XEN."),
        ["Padrão (1,0)"] = ("Default (1.0)", "Por defecto (1,0)", "По умолчанию (1,0)"),
        ["Ainda não tem o que pré-compilar: jogue um pouco pelo launcher (o {0} anota os shaders que o jogo usa), feche o jogo e pré-compile."] =
            ("Nothing to precompile yet: play a bit through the launcher ({0} notes down the shaders the game uses), close the game and precompile.",
             "Aún no hay nada que precompilar: juega un poco desde el launcher ({0} anota los shaders que usa el juego), cierra el juego y precompila.",
             "Пока нечего компилировать: поиграйте немного через лаунчер ({0} запоминает шейдеры игры), закройте игру и запустите компиляцию."),
        ["Equilibrado · sem geração de quadros"] = ("Balanced · no frame generation", "Equilibrado · sin generación de fotogramas", "Баланс · без генерации кадров"),
        ["Equilibrado · FSR 2x"] = ("Balanced · FSR 2x", "Equilibrado · FSR 2x", "Баланс · FSR 2x"),
        ["Máximo FPS · FSR 2x"] = ("Max FPS · FSR 2x", "Máximo FPS · FSR 2x", "Макс. FPS · FSR 2x"),
        // ---- aviso da primeira abertura
        ["VERSÃO DE TESTE"] = ("TEST BUILD", "VERSIÓN DE PRUEBA", "ТЕСТОВАЯ ВЕРСИЯ"),
        ["Leia uma vez"] = ("Read this once", "Léelo una vez", "Прочитайте один раз"),
        ["PORT EXPERIMENTAL."] = ("EXPERIMENTAL PORT.", "PORT EXPERIMENTAL.", "ЭКСПЕРИМЕНТАЛЬНЫЙ ПОРТ."),
        ["Não é uma versão estável."] = ("This is not a stable release.", "No es una versión estable.", "Это не стабильная версия."),
        ["ESPERE"] = ("EXPECT", "ESPERA", "ОЖИДАЙТЕ"),
        ["problemas de desempenho."] = ("performance problems.", "problemas de rendimiento.", "проблем с производительностью."),
        ["FPS baixo e bugs."] = ("low FPS and bugs.", "FPS bajos y errores.", "низкий FPS и баги."),
        ["a gente melhorando a cada versão."] = ("us to make it better with every release.", "que lo mejoremos en cada versión.", "что с каждой версией будет лучше."),
        ["Este é um projeto da comunidade: no fim das contas, somos pessoas comuns na internet. O que você roda e o que faz com isso é responsabilidade sua. O launcher e os ports vêm sem nenhuma garantia, e os autores não se responsabilizam por danos ou perdas causados pelo uso. Você precisa da sua própria cópia do jogo, obtida legalmente. Nada do jogo vem junto ou é distribuído aqui."] =
            ("This is a community project: at the end of the day, we're just people on the internet. What you run and what you do with it is on you. The launcher and the ports come with no warranty of any kind, and the authors aren't liable for any damage or loss from using them. You need your own legally obtained copy of the game. Nothing from the game is included or distributed here.",
             "Este es un proyecto de la comunidad: al final, somos gente común en internet. Lo que ejecutas y lo que haces con ello es tu responsabilidad. El launcher y los ports no tienen ninguna garantía, y los autores no se hacen responsables de daños o pérdidas por su uso. Necesitas tu propia copia del juego, obtenida legalmente. Nada del juego viene incluido ni se distribuye aquí.",
             "Это проект сообщества: в конце концов, мы просто люди из интернета. Что вы запускаете и что с этим делаете — ваша ответственность. Лаунчер и порты предоставляются без каких-либо гарантий, и авторы не несут ответственности за ущерб или потери от их использования. Нужна ваша собственная законно полученная копия игры. Ничего из игры здесь не входит и не распространяется."),
        ["ENTENDI"] = ("I UNDERSTAND", "ENTENDIDO", "ПОНЯТНО"),
        // ---- presets
        ["PRESET RÁPIDO"] = ("QUICK PRESET", "AJUSTE RÁPIDO", "БЫСТРЫЙ ПРЕСЕТ"),
        ["Muda várias opções de uma vez. Depois dá para ajustar uma por uma aqui embaixo."] =
            ("Changes several options at once. You can still fine-tune each one below.",
             "Cambia varias opciones a la vez. Después puedes ajustar cada una aquí abajo.",
             "Меняет сразу несколько настроек. Потом каждую можно подправить ниже."),
        ["Qualidade"] = ("Quality", "Calidad", "Качество"),
        ["Equilíbrio"] = ("Balanced", "Equilibrio", "Баланс"),
        ["Desempenho"] = ("Performance", "Rendimiento", "Производительность"),
        ["Series X 1440p · DLSS Quality"] = ("Series X 1440p · DLSS Quality", "Series X 1440p · DLSS Quality", "Series X 1440p · DLSS Quality"),
        ["1080p → 1440p · DLSS Balanced · 2x"] = ("1080p → 1440p · DLSS Balanced · 2x", "1080p → 1440p · DLSS Balanced · 2x", "1080p → 1440p · DLSS Balanced · 2x"),
        ["Series S · DLSS Performance · 2x"] = ("Series S · DLSS Performance · 2x", "Series S · DLSS Performance · 2x", "Series S · DLSS Performance · 2x"),
        ["Personalizado: as opções não batem com nenhum preset."] = ("Custom: the options don't match any preset.", "Personalizado: las opciones no coinciden con ningún ajuste.", "Свои настройки: не совпадают ни с одним пресетом."),
        ["✓ Preset aplicado, vale no JOGAR"] = ("✓ Preset applied, takes effect on PLAY", "✓ Ajuste aplicado, vale al JUGAR", "✓ Пресет применён, при запуске"),
        // ---- backup dos saves
        ["Backup dos saves"] = ("Save backups", "Copia de las partidas", "Резервные копии сохранений"),
        ["BACKUP DOS SAVES"] = ("SAVE BACKUPS", "COPIA DE LAS PARTIDAS", "РЕЗЕРВНЫЕ КОПИИ СОХРАНЕНИЙ"),
        ["Guarda uma cópia do seu progresso em zip. O launcher acha a pasta dos saves sozinho, mas dá para escolher outra. Para restaurar, o jogo precisa estar fechado: o save atual é guardado antes de trocar."] =
            ("Keeps a zip copy of your progress. The launcher finds the save folder on its own, but you can pick another. To restore, the game has to be closed: the current save is backed up before it's replaced.",
             "Guarda una copia de tu progreso en zip. El launcher encuentra la carpeta de partidas solo, pero puedes elegir otra. Para restaurar, el juego tiene que estar cerrado: la partida actual se guarda antes de reemplazarla.",
             "Сохраняет копию прогресса в zip. Лаунчер сам находит папку сохранений, но можно выбрать другую. Для восстановления игра должна быть закрыта: текущее сохранение копируется перед заменой."),
        ["FAZER BACKUP AGORA"] = ("BACK UP NOW", "HACER COPIA AHORA", "СДЕЛАТЬ КОПИЮ"),
        ["PASTA DOS SAVES"] = ("SAVE FOLDER", "CARPETA DE PARTIDAS", "ПАПКА СОХРАНЕНИЙ"),
        ["PASTA DOS BACKUPS"] = ("BACKUP FOLDER", "CARPETA DE COPIAS", "ПАПКА КОПИЙ"),
        ["AUTOMÁTICA"] = ("AUTOMATIC", "AUTOMÁTICA", "АВТО"),
        ["Volta para a pasta que o launcher acha sozinho"] = ("Goes back to the folder the launcher finds on its own", "Vuelve a la carpeta que el launcher encuentra solo", "Вернуть папку, которую лаунчер находит сам"),
        ["ABRIR"] = ("OPEN", "ABRIR", "ОТКРЫТЬ"),
        ["Backup automático ao clicar em JOGAR (guarda os 10 últimos)"] = ("Automatic backup when you click PLAY (keeps the last 10)", "Copia automática al hacer clic en JUGAR (guarda las 10 últimas)", "Автокопия при нажатии «Играть» (хранит 10 последних)"),
        ["BACKUPS"] = ("BACKUPS", "COPIAS", "КОПИИ"),
        ["Ainda não tem save: jogue e salve uma vez"] = ("No save yet: play and save once", "Aún no hay partida: juega y guarda una vez", "Сохранений пока нет: сыграйте и сохранитесь"),
        ["Nenhum backup ainda."] = ("No backups yet.", "Aún no hay copias.", "Копий пока нет."),
        ["automático"] = ("automatic", "automática", "авто"),
        ["CONFIRMAR"] = ("CONFIRM", "CONFIRMAR", "ПОДТВЕРДИТЬ"),
        ["RESTAURAR"] = ("RESTORE", "RESTAURAR", "ВОССТАНОВИТЬ"),
        ["✓ Backup feito: {0}"] = ("✓ Backed up: {0}", "✓ Copia hecha: {0}", "✓ Копия готова: {0}"),
        ["Não deu para fazer o backup: {0}"] = ("Couldn't back up: {0}", "No se pudo hacer la copia: {0}", "Не удалось сделать копию: {0}"),
        ["Não achei a pasta dos saves. Jogue e salve uma vez, ou escolha a pasta em ALTERAR."] = ("Couldn't find the save folder. Play and save once, or pick the folder with CHANGE.", "No encontré la carpeta de partidas. Juega y guarda una vez, o elige la carpeta en CAMBIAR.", "Папка сохранений не найдена. Сыграйте и сохранитесь или выберите папку кнопкой «Изменить»."),
        ["Feche o jogo antes de restaurar: aberto, ele grava o save de novo por cima."] = ("Close the game before restoring: while it's open it writes the save over again.", "Cierra el juego antes de restaurar: abierto, vuelve a guardar encima.", "Закройте игру перед восстановлением: открытая игра перезапишет сохранение."),
        ["Clique em CONFIRMAR para trocar o save atual por este. O atual é guardado antes."] = ("Click CONFIRM to replace the current save with this one. The current one is backed up first.", "Haz clic en CONFIRMAR para cambiar la partida actual por esta. La actual se guarda antes.", "Нажмите «Подтвердить», чтобы заменить текущее сохранение этим. Текущее будет скопировано."),
        ["✓ Save restaurado."] = ("✓ Save restored.", "✓ Partida restaurada.", "✓ Сохранение восстановлено."),
        ["✓ Save restaurado. O anterior ficou em {0}"] = ("✓ Save restored. The previous one is in {0}", "✓ Partida restaurada. La anterior quedó en {0}", "✓ Восстановлено. Прежнее сохранено в {0}"),
        ["Escolha a pasta dos saves"] = ("Choose the save folder", "Elige la carpeta de partidas", "Выберите папку сохранений"),
        ["Escolha onde guardar os backups"] = ("Choose where to keep the backups", "Elige dónde guardar las copias", "Выберите, где хранить копии"),
        ["Victory novo: refazer"] = ("New Victory: redo", "Victory nuevo: rehacer", "Новый Victory: повторить"),
        ["Driver de vídeo novo: refazer"] = ("New graphics driver: redo", "Driver de video nuevo: rehacer", "Новый драйвер: повторить"),
        ["Placa ou driver de vídeo novo: pré-compile de novo"] = ("New graphics card or driver: precompile again", "Tarjeta o driver de video nuevo: precompila otra vez", "Новая видеокарта или драйвер: скомпилируйте снова"),
        ["Vale pré-compilar os shaders de novo"] = ("Worth precompiling the shaders again", "Conviene precompilar los shaders otra vez", "Стоит снова скомпилировать шейдеры"),
        ["A placa ou o driver de vídeo mudou. Refaz só o que precisa."] = ("The graphics card or driver changed. Only redoes what's needed.", "Cambió la tarjeta o el driver de video. Solo rehace lo necesario.", "Сменилась видеокарта или драйвер. Переделает только нужное."),
        ["O Victory foi para a {0}. Refaz só o que mudou."] = ("Victory moved to {0}. Only redoes what changed.", "Victory pasó a la {0}. Solo rehace lo que cambió.", "Victory обновлён до {0}. Переделает только изменённое."),
        // ---- cartão de status
        ["VICTORY"] = ("VICTORY", "VICTORY", "VICTORY"),
        ["SHADERS"] = ("SHADERS", "SHADERS", "ШЕЙДЕРЫ"),
        ["CONTROLE"] = ("CONTROLLER", "MANDO", "ГЕЙМПАД"),
        ["Procurando..."] = ("Looking...", "Buscando...", "Поиск..."),
        ["Não pré-compilados"] = ("Not precompiled", "Sin precompilar", "Не скомпилированы"),
        ["Pré-compilados ✓"] = ("Precompiled ✓", "Precompilados ✓", "Скомпилированы ✓"),
        ["Victory novo: pré-compile de novo"] = ("New Victory: precompile again", "Victory nuevo: precompila otra vez", "Новый Victory: скомпилируйте снова"),
        ["Pré-compilando · etapa {0} de 3 · {1}%"] = ("Precompiling · step {0} of 3 · {1}%", "Precompilando · paso {0} de 3 · {1}%", "Компиляция · этап {0} из 3 · {1}%"),
        ["Pré-compilando · etapa {0} de 3"] = ("Precompiling · step {0} of 3", "Precompilando · paso {0} de 3", "Компиляция · этап {0} из 3"),
        ["{0} ✓"] = ("{0} ✓", "{0} ✓", "{0} ✓"),
        ["{0} · o Victory não lê"] = ("{0} · Victory can't read it", "{0} · Victory no lo lee", "{0} · Victory не читает"),
        ["Nenhum · joga no mouse e teclado"] = ("None · playing with mouse and keyboard", "Ninguno · se juega con ratón y teclado", "Нет · игра на мыши и клавиатуре"),
        ["Nenhum conectado"] = ("None connected", "Ninguno conectado", "Не подключён"),
        ["→ {0} disponível"] = ("→ {0} available", "→ {0} disponible", "→ доступна {0}"),
        ["{0} · a mais recente ✓"] = ("{0} · latest ✓", "{0} · la más reciente ✓", "{0} · последняя ✓"),

        // ---- aviso de versão nova
        ["ATUALIZAR"] = ("UPDATE", "ACTUALIZAR", "ОБНОВИТЬ"),
        ["Depois"] = ("Later", "Después", "Позже"),
        ["Launcher do Rafa v{0} disponível"] = ("Launcher do Rafa v{0} is available", "Launcher do Rafa v{0} disponible", "Доступен Launcher do Rafa v{0}"),
        ["Atualiza e reabre em segundos."] = ("Updates and reopens in seconds.", "Se actualiza y se reabre en segundos.", "Обновится и перезапустится за секунды."),
        ["Victory {0} disponível"] = ("Victory {0} is available", "Victory {0} disponible", "Доступен Victory {0}"),
        ["Você está na {0}. Veja as novidades ao lado."] = ("You're on {0}. See what's new on the side.", "Tienes la {0}. Mira las novedades al lado.", "У вас {0}. Что нового — справа."),

        // ---- controle
        ["Procurando controle..."] = ("Looking for a controller...", "Buscando mando...", "Поиск геймпада..."),
        ["controle de Xbox"] = ("Xbox controller", "mando de Xbox", "геймпад Xbox"),
        ["{0} controles de Xbox"] = ("{0} Xbox controllers", "{0} mandos de Xbox", "геймпадов Xbox: {0}"),
        ["Controle conectado: {0} ✓"] = ("Controller connected: {0} ✓", "Mando conectado: {0} ✓", "Геймпад подключён: {0} ✓"),
        ["O mouse e teclado está ligado, e com ele o Victory ignora o controle de Xbox. Ao clicar em JOGAR o launcher desliga o mouse e teclado enquanto o controle estiver conectado, e liga de novo quando não estiver."] =
            ("Mouse and keyboard is on, and with it Victory ignores Xbox controllers. When you click PLAY, the launcher turns mouse and keyboard off while the controller is connected, and back on when it isn't.",
             "El ratón y teclado está activado, y con él Victory ignora los mandos de Xbox. Al hacer clic en JUGAR, el launcher desactiva el ratón y teclado mientras el mando esté conectado, y lo vuelve a activar cuando no lo esté.",
             "Включены мышь и клавиатура, а с ними Victory не видит геймпад Xbox. При нажатии «Играть» лаунчер выключит мышь и клавиатуру, пока геймпад подключён, и включит снова, когда его не будет."),
        ["O Victory lê esse controle direto. É só jogar."] = ("Victory reads this controller directly. Just play.", "Victory lee este mando directamente. Solo juega.", "Victory читает этот геймпад напрямую. Просто играйте."),
        ["Controle que o Victory não lê: {0}"] = ("Controller Victory can't read: {0}", "Mando que Victory no lee: {0}", "Геймпад, который Victory не читает: {0}"),
        ["O Victory lê controles de Xbox (XInput) e os de PlayStation 4 e 5. Para os outros, abra pelo Steam com o Steam Input ligado, ou use o DS4Windows ou o x360ce, para o controle aparecer como um de Xbox."] =
            ("Victory reads Xbox (XInput) controllers and PlayStation 4 and 5 ones. For others, launch through Steam with Steam Input on, or use DS4Windows or x360ce, so the controller shows up as an Xbox one.",
             "Victory lee mandos de Xbox (XInput) y los de PlayStation 4 y 5. Para los demás, ábrelo desde Steam con Steam Input activado, o usa DS4Windows o x360ce, para que el mando aparezca como uno de Xbox.",
             "Victory читает геймпады Xbox (XInput) и PlayStation 4 и 5. Для других запускайте через Steam с включённым Steam Input или используйте DS4Windows или x360ce, чтобы геймпад определялся как Xbox."),
        ["Nenhum controle: joga no mouse e teclado"] = ("No controller: playing with mouse and keyboard", "Sin mando: se juega con ratón y teclado", "Геймпада нет: игра на мыши и клавиатуре"),
        ["Nenhum controle conectado"] = ("No controller connected", "Ningún mando conectado", "Геймпад не подключён"),
        ["Xbox (sem XInput)"] = ("Xbox (no XInput)", "Xbox (sin XInput)", "Xbox (без XInput)"),
        ["controle genérico ({0})"] = ("generic controller ({0})", "mando genérico ({0})", "обычный геймпад ({0})"),
        ["Pode conectar um controle de Xbox ou de PlayStation 4/5 a qualquer momento."] = ("You can connect an Xbox or PlayStation 4/5 controller at any time.", "Puedes conectar un mando de Xbox o de PlayStation 4/5 en cualquier momento.", "Геймпад Xbox или PlayStation 4/5 можно подключить в любой момент."),

        // ---- AMD (RAZDA4A XEN)
        ["Espere terminar o que está rodando para trocar."] = ("Wait for what's running to finish before switching.", "Espera a que termine lo que está en marcha para cambiar.", "Дождитесь окончания текущей операции, чтобы переключиться."),
        ["No jogo, F2 ou ~ liga o mouse. Ou configure aqui:"] = ("In game, F2 or ~ turns on the mouse. Or set it up here:", "En el juego, F2 o ~ activa el ratón. O configúralo aquí:", "В игре F2 или ~ включает мышь. Или настройте здесь:"),
        ["Perfil, geração de quadros e as opções do XEN"] = ("Profile, frame generation and the XEN options", "Perfil, generación de fotogramas y las opciones de XEN", "Профиль, генерация кадров и настройки XEN"),
        ["Configurações do RAZDA4A XEN"] = ("RAZDA4A XEN settings", "Ajustes de RAZDA4A XEN", "Настройки RAZDA4A XEN"),
        ["CONFIGURAÇÕES DO RAZDA4A XEN"] = ("RAZDA4A XEN SETTINGS", "AJUSTES DE RAZDA4A XEN", "НАСТРОЙКИ RAZDA4A XEN"),
        ["As mesmas opções do launcher do XEN. Cada mudança já fica salva e vale quando você clicar em JOGAR. \"Padrão do perfil\" deixa valer o que o perfil escolhido define. No jogo: F2 ou ~ liga o mouse na câmera, F3 mostra o painel."] = ("The same options as the XEN launcher. Every change is saved right away and applies when you click PLAY. \"Profile default\" keeps what the chosen profile sets. In game: F2 or ~ turns on mouse-look, F3 shows the panel.", "Las mismas opciones del launcher de XEN. Cada cambio se guarda al momento y vale cuando hagas clic en JUGAR. \"Por defecto del perfil\" deja lo que define el perfil elegido. En el juego: F2 o ~ activa el ratón en la cámara, F3 muestra el panel.", "Те же настройки, что в лаунчере XEN. Каждое изменение сразу сохраняется и действует при нажатии «Играть». «Как в профиле» оставляет то, что задаёт выбранный профиль. В игре: F2 или ~ включает обзор мышью, F3 показывает панель."),
        ["PADRÃO DO XEN"] = ("XEN DEFAULTS", "POR DEFECTO DE XEN", "ПО УМОЛЧАНИЮ XEN"),
        ["Volta todas as opções do XEN ao padrão (perfil Equilibrado)"] = ("Resets all XEN options to the defaults (Balanced profile)", "Vuelve todas las opciones de XEN a los valores por defecto (perfil Equilibrado)", "Сбрасывает все настройки XEN (профиль «Сбалансированный»)"),
        ["Monta os pipelines das partidas anteriores e guarda na biblioteca, para o jogo não travar montando eles enquanto você joga. Jogue um pouco antes (a primeira partida ensina quais são), feche o jogo e pré-compile. Se parar no meio, o que já foi feito fica guardado. Uma versão nova do XEN ou do driver de vídeo pode pedir de novo."] = ("Builds the pipelines from your previous sessions and stores them in the library, so the game doesn't stutter building them while you play. Play a little first (the first session teaches which ones), close the game and precompile. If it stops halfway, what's done is kept. A new XEN version or video driver may ask for it again.", "Monta los pipelines de las partidas anteriores y los guarda en la biblioteca, para que el juego no se trabe montándolos mientras juegas. Juega un poco antes (la primera partida enseña cuáles son), cierra el juego y precompila. Si se detiene a mitad, lo hecho queda guardado. Una versión nueva de XEN o del driver de vídeo puede pedirlo de nuevo.", "Собирает конвейеры из прошлых сессий и сохраняет в библиотеку, чтобы игра не подтормаживала, собирая их во время игры. Сначала немного поиграйте (первая сессия покажет, какие нужны), закройте игру и запустите предкомпиляцию. Если прервать, сделанное сохранится. Новая версия XEN или видеодрайвера может потребовать повторить."),
        ["⚠ Sua placa: {0}. Para NVIDIA, escolha NVIDIA."] = ("⚠ Your card: {0}. For NVIDIA, choose NVIDIA.", "⚠ Tu tarjeta: {0}. Para NVIDIA, elige NVIDIA.", "⚠ Ваша видеокарта: {0}. Для NVIDIA выберите NVIDIA."),
        ["⚠ Sua placa: {0}. Para AMD, escolha AMD."] = ("⚠ Your card: {0}. For AMD, choose AMD.", "⚠ Tu tarjeta: {0}. Para AMD, elige AMD.", "⚠ Ваша видеокарта: {0}. Для AMD выберите AMD."),
        ["Sua placa: {0}"] = ("Your card: {0}", "Tu tarjeta: {0}", "Ваша видеокарта: {0}"),
        ["Victory NVIDIA: para placas GeForce RTX e GTX 16"] = ("Victory NVIDIA: for GeForce RTX and GTX 16 cards", "Victory NVIDIA: para tarjetas GeForce RTX y GTX 16", "Victory NVIDIA: для видеокарт GeForce RTX и GTX 16"),
        ["RAZDA4A XEN: para placas Radeon RX 6000, 7000 e 9000 (RDNA2 ou mais nova)"] = ("RAZDA4A XEN: for Radeon RX 6000, 7000 and 9000 cards (RDNA2 or newer)", "RAZDA4A XEN: para tarjetas Radeon RX 6000, 7000 y 9000 (RDNA2 o más nueva)", "RAZDA4A XEN: для видеокарт Radeon RX 6000, 7000 и 9000 (RDNA2 и новее)"),
        ["sixmoon (em teste): outro port para placas NVIDIA RTX, com menu F1 próprio. Pode ter problemas."] = ("sixmoon (testing): another port for NVIDIA RTX cards, with its own F1 menu. It may have problems.", "sixmoon (en prueba): otro port para tarjetas NVIDIA RTX, con su propio menú F1. Puede tener problemas.", "sixmoon (тест): ещё один порт для видеокарт NVIDIA RTX, со своим меню F1. Возможны проблемы."),
        ["TESTE"] = ("TEST", "PRUEBA", "ТЕСТ"),
        ["sixmoon (teste)"] = ("sixmoon (test)", "sixmoon (prueba)", "sixmoon (тест)"),
        ["Em teste. No jogo, F1 abre o menu do sixmoon: configurações, teclas e shaders."] = ("Testing. In game, F1 opens sixmoon's menu: settings, keys and shaders.", "En prueba. En el juego, F1 abre el menú de sixmoon: ajustes, teclas y shaders.", "Тест. В игре F1 открывает меню sixmoon: настройки, клавиши и шейдеры."),
        ["Selecione a pasta do jogo: o sixmoon fica numa pasta dentro dela."] = ("Select the game folder: sixmoon goes in a folder inside it.", "Selecciona la carpeta del juego: sixmoon va en una carpeta dentro de ella.", "Выберите папку игры: sixmoon будет в папке внутри неё."),
        ["{0} · pode não funcionar"] = ("{0} · may not work", "{0} · puede no funcionar", "{0} · может не работать"),
        ["O sixmoon lê controles de Xbox e de PlayStation, e o mouse e teclado ao mesmo tempo. Para outros controles, use o Steam Input ou o DS4Windows."] = ("sixmoon reads Xbox and PlayStation controllers, and mouse and keyboard at the same time. For other controllers, use Steam Input or DS4Windows.", "sixmoon lee mandos de Xbox y de PlayStation, y el ratón y teclado a la vez. Para otros mandos, usa Steam Input o DS4Windows.", "sixmoon читает геймпады Xbox и PlayStation, а также мышь и клавиатуру одновременно. Для других геймпадов используйте Steam Input или DS4Windows."),
        ["O sixmoon joga no mouse e teclado (as teclas mudam no F1, CONTROLES). Pode conectar um controle a qualquer momento."] = ("sixmoon plays with mouse and keyboard (change the keys in F1, CONTROLS). You can connect a controller at any time.", "sixmoon se juega con ratón y teclado (las teclas se cambian en F1, CONTROLES). Puedes conectar un mando en cualquier momento.", "В sixmoon можно играть на мыши и клавиатуре (клавиши меняются в F1, УПРАВЛЕНИЕ). Геймпад можно подключить в любой момент."),
        ["Launcher do Rafa · bom jogo!"] = ("Launcher do Rafa · have fun!", "Launcher do Rafa · ¡buen juego!", "Launcher do Rafa · приятной игры!"),
        ["Escolha a pasta do jogo."] = ("Choose the game folder.", "Elige la carpeta del juego.", "Выберите папку игры."),
        ["O RAZDA4A XEN já está aberto. Feche o jogo antes de abrir de novo."] = ("RAZDA4A XEN is already open. Close the game before opening it again.", "RAZDA4A XEN ya está abierto. Cierra el juego antes de abrirlo de nuevo.", "RAZDA4A XEN уже запущен. Закройте игру, прежде чем открывать снова."),
        ["Não achei o executável do jogo nesta pasta."] = ("Couldn't find the game executable in this folder.", "No encontré el ejecutable del juego en esta carpeta.", "В этой папке нет исполняемого файла игры."),
        ["Selecione a pasta do jogo: o RAZDA4A XEN fica numa pasta dentro dela."] = ("Select the game folder: RAZDA4A XEN goes in a folder inside it.", "Selecciona la carpeta del juego: RAZDA4A XEN va en una carpeta dentro de ella.", "Выберите папку игры: RAZDA4A XEN будет в папке внутри неё."),
        ["{0} pronto. Falta só apontar a pasta com o seu dump do jogo."] = ("{0} is ready. Just point to the folder with your game dump.", "{0} listo. Solo falta indicar la carpeta con tu dump del juego.", "{0} готов. Осталось указать папку с вашим дампом игры."),
        ["✓ Salvo. Pré-compile os shaders antes de jogar com este perfil."] = ("✓ Saved. Precompile the shaders before playing with this profile.", "✓ Guardado. Precompila los shaders antes de jugar con este perfil.", "✓ Сохранено. Перед игрой с этим профилем предкомпилируйте шейдеры."),
        ["Tudo de volta ao padrão do XEN."] = ("Everything back to the XEN defaults.", "Todo vuelve a los valores por defecto de XEN.", "Всё сброшено к настройкам XEN по умолчанию."),
        ["{0} {1} disponível"] = ("{0} {1} is available", "{0} {1} disponible", "Доступен {0} {1}"),
        ["O {0} foi para a {1}. Refaz só o que mudou."] = ("{0} moved to {1}. Only what changed is redone.", "{0} pasó a la {1}. Solo se rehace lo que cambió.", "{0} обновился до {1}. Пересоберётся только изменённое."),
        ["{0} · o XEN não lê"] = ("{0} · XEN can't read it", "{0} · XEN no lo lee", "{0} · XEN не читает"),
        ["O RAZDA4A XEN lê controles de Xbox (XInput). Para os de PlayStation e outros, abra pelo Steam com o Steam Input ligado, ou use o DS4Windows, para o controle aparecer como um de Xbox. No mouse e teclado: F2 ou ~ liga o mouse na câmera."] = ("RAZDA4A XEN reads Xbox (XInput) controllers. For PlayStation and others, launch through Steam with Steam Input on, or use DS4Windows, so the controller shows up as an Xbox one. On mouse and keyboard: F2 or ~ turns on mouse-look.", "RAZDA4A XEN lee mandos de Xbox (XInput). Para los de PlayStation y otros, ábrelo desde Steam con Steam Input activado, o usa DS4Windows, para que el mando aparezca como uno de Xbox. Con ratón y teclado: F2 o ~ activa el ratón en la cámara.", "RAZDA4A XEN читает геймпады Xbox (XInput). Для PlayStation и других запускайте через Steam с включённым Steam Input или используйте DS4Windows, чтобы геймпад определялся как Xbox. На мыши и клавиатуре: F2 или ~ включает обзор мышью."),
        ["controle de Xbox ✓"] = ("Xbox controller ✓", "mando de Xbox ✓", "геймпад Xbox ✓"),
        ["{0} controles de Xbox ✓"] = ("{0} Xbox controllers ✓", "{0} mandos de Xbox ✓", "геймпадов Xbox: {0} ✓"),
        ["O RAZDA4A XEN lê esse controle direto. É só jogar. O mouse e teclado também funcionam: F2 ou ~ liga o mouse na câmera."] = ("RAZDA4A XEN reads this controller directly. Just play. Mouse and keyboard work too: F2 or ~ turns on mouse-look.", "RAZDA4A XEN lee este mando directamente. Solo juega. El ratón y teclado también funcionan: F2 o ~ activa el ratón en la cámara.", "RAZDA4A XEN читает этот геймпад напрямую. Просто играйте. Мышь и клавиатура тоже работают: F2 или ~ включает обзор мышью."),
        ["O RAZDA4A XEN lê controles de Xbox (XInput). Para os outros, abra pelo Steam com o Steam Input ligado, ou use o DS4Windows ou o x360ce, para o controle aparecer como um de Xbox."] = ("RAZDA4A XEN reads Xbox (XInput) controllers. For others, launch through Steam with Steam Input on, or use DS4Windows or x360ce, so the controller shows up as an Xbox one.", "RAZDA4A XEN lee mandos de Xbox (XInput). Para los demás, ábrelo desde Steam con Steam Input activado, o usa DS4Windows o x360ce, para que el mando aparezca como uno de Xbox.", "RAZDA4A XEN читает геймпады Xbox (XInput). Для других запускайте через Steam с включённым Steam Input или используйте DS4Windows или x360ce, чтобы геймпад определялся как Xbox."),
        ["No jogo, F2 ou ~ liga o mouse na câmera (Esc solta o cursor). Pode conectar um controle de Xbox a qualquer momento."] = ("In game, F2 or ~ turns on mouse-look (Esc releases the cursor). You can connect an Xbox controller at any time.", "En el juego, F2 o ~ activa el ratón en la cámara (Esc suelta el cursor). Puedes conectar un mando de Xbox en cualquier momento.", "В игре F2 или ~ включает обзор мышью (Esc отпускает курсор). Геймпад Xbox можно подключить в любой момент."),
        ["Pré-compilando · etapa {0} de {1} · {2}%"] = ("Precompiling · step {0} of {1} · {2}%", "Precompilando · paso {0} de {1} · {2}%", "Предкомпиляция · этап {0} из {1} · {2}%"),
        ["Pré-compilando · etapa {0} de {1}"] = ("Precompiling · step {0} of {1}", "Precompilando · paso {0} de {1}", "Предкомпиляция · этап {0} из {1}"),
        ["{0} novo: refazer"] = ("New {0}: redo", "{0} nuevo: rehacer", "Новый {0}: повторить"),
        ["Primeiro o {0} precisa estar instalado na pasta do jogo (a com o game_scarlett_master.exe)."] = ("First {0} must be installed in the game folder (the one with game_scarlett_master.exe).", "Primero {0} debe estar instalado en la carpeta del juego (la que tiene game_scarlett_master.exe).", "Сначала {0} должен быть установлен в папку игры (с game_scarlett_master.exe)."),
        ["Feche o jogo antes: a pré-compilação não roda junto com ele."] = ("Close the game first: precompiling can't run alongside it.", "Cierra el juego antes: la precompilación no funciona a la vez.", "Сначала закройте игру: предкомпиляция не работает одновременно с ней."),
        ["✓ Nada novo para montar. Jogue um pouco (o jogo aprende quais são), feche e pré-compile de novo."] = ("✓ Nothing new to build. Play a little (the game learns which ones), close it and precompile again.", "✓ Nada nuevo que montar. Juega un poco (el juego aprende cuáles son), ciérralo y precompila de nuevo.", "✓ Собирать нечего. Немного поиграйте (игра запомнит нужные), закройте и повторите предкомпиляцию."),
        ["O {0} parou com este aviso:"] = ("{0} stopped with this message:", "{0} se detuvo con este aviso:", "{0} остановился с сообщением:"),
        ["Perfil"] = ("Profile", "Perfil", "Профиль"),
        ["Equilibrado serve para quase todo mundo. Modo seguro: placas de 8 a 12 GB. Pouca memória: 16 GB de RAM com SSD NVMe. Máximo FPS: pré-compile os shaders antes."] = ("Balanced suits almost everyone. Safe mode: 8 to 12 GB cards. Low memory: 16 GB of RAM with an NVMe SSD. Max FPS: precompile the shaders first.", "Equilibrado sirve para casi todos. Modo seguro: tarjetas de 8 a 12 GB. Poca memoria: 16 GB de RAM con SSD NVMe. Máximo FPS: precompila los shaders antes.", "«Сбалансированный» подходит почти всем. Безопасный: видеокарты на 8–12 ГБ. Мало памяти: 16 ГБ ОЗУ и SSD NVMe. Максимум FPS: сначала предкомпилируйте шейдеры."),
        ["Equilibrado (padrão)"] = ("Balanced (default)", "Equilibrado (por defecto)", "Сбалансированный (по умолчанию)"),
        ["Máximo FPS (experimental)"] = ("Max FPS (experimental)", "Máximo FPS (experimental)", "Максимум FPS (экспериментальный)"),
        ["Modo seguro (8 a 12 GB)"] = ("Safe mode (8 to 12 GB)", "Modo seguro (8 a 12 GB)", "Безопасный (8–12 ГБ)"),
        ["Pouca memória (16 GB)"] = ("Low memory (16 GB)", "Poca memoria (16 GB)", "Мало памяти (16 ГБ)"),
        ["Experimental CBV"] = ("Experimental CBV", "CBV experimental", "Экспериментальный CBV"),
        ["GERAL"] = ("GENERAL", "GENERAL", "ОБЩЕЕ"),
        ["Geração de quadros (FSR)"] = ("Frame generation (FSR)", "Generación de fotogramas (FSR)", "Генерация кадров (FSR)"),
        ["Coloca um quadro extra entre cada quadro de verdade: dobra o FPS mostrado. Usa uns 300 a 400 MB de vídeo e adiciona um pouco de atraso."] = ("Inserts an extra frame between each real frame: doubles the displayed FPS. Uses about 300 to 400 MB of VRAM and adds a little latency.", "Pone un fotograma extra entre cada fotograma real: duplica los FPS mostrados. Usa unos 300 a 400 MB de vídeo y añade algo de retraso.", "Вставляет дополнительный кадр между настоящими: удваивает отображаемый FPS. Занимает около 300–400 МБ видеопамяти и немного добавляет задержку."),
        ["Ligada (2x)"] = ("On (2x)", "Activada (2x)", "Включена (2x)"),
        ["Desligada (menos atraso)"] = ("Off (less latency)", "Desactivada (menos retraso)", "Выключена (меньше задержка)"),
        ["Pular vídeos de abertura"] = ("Skip intro videos", "Saltar vídeos de inicio", "Пропускать вступительные видео"),
        ["Pula os vídeos do início sem mexer nos arquivos do jogo. Os vídeos durante o jogo continuam."] = ("Skips the startup videos without touching game files. In-game videos stay.", "Salta los vídeos del inicio sin tocar los archivos del juego. Los vídeos durante el juego siguen.", "Пропускает стартовые видео, не трогая файлы игры. Видео в самой игре остаются."),
        ["Não"] = ("No", "No", "Нет"),
        ["Pular"] = ("Skip", "Saltar", "Пропускать"),
        ["IMAGEM"] = ("DISPLAY", "IMAGEN", "ИЗОБРАЖЕНИЕ"),
        ["VSync"] = ("VSync", "VSync", "VSync"),
        ["Sincroniza com o monitor: menos tearing, mais atraso. O Modo seguro já liga."] = ("Syncs to the monitor: less tearing, more latency. Safe mode already turns it on.", "Sincroniza con el monitor: menos tearing, más retraso. El modo seguro ya lo activa.", "Синхронизирует с монитором: меньше разрывов, больше задержка. В безопасном режиме уже включён."),
        ["Permitir tearing"] = ("Allow tearing", "Permitir tearing", "Разрешить разрывы"),
        ["Com o VSync desligado, deixa a imagem sair na hora: o menor atraso, bom em monitor FreeSync."] = ("With VSync off, frames go out immediately: the lowest latency, good on FreeSync monitors.", "Con el VSync desactivado, la imagen sale al instante: el menor retraso, bueno en monitores FreeSync.", "При выключенном VSync кадр выводится сразу: минимальная задержка, хорошо для мониторов FreeSync."),
        ["Geração de quadros sem HUD"] = ("HUD-less frame generation", "Generación de fotogramas sin HUD", "Генерация кадров без HUD"),
        ["Gera os quadros extras sem o HUD: minimapa e textos sem fantasma."] = ("Generates the extra frames without the HUD: no ghosting on the minimap and text.", "Genera los fotogramas extra sin el HUD: minimapa y textos sin fantasmas.", "Создаёт дополнительные кадры без HUD: миникарта и текст без двоения."),
        ["Painel de desempenho (F3)"] = ("Performance panel (F3)", "Panel de rendimiento (F3)", "Панель производительности (F3)"),
        ["FPS de verdade e com geração de quadros, gráfico de tempo por quadro, uso de vídeo, RAM e processador. Também abre e fecha com F3."] = ("Real and frame-generated FPS, frame-time graph, VRAM, RAM and CPU usage. Also toggles with F3.", "FPS reales y con generación de fotogramas, gráfico de tiempo por fotograma, uso de vídeo, RAM y procesador. También se abre y cierra con F3.", "Настоящий FPS и с генерацией кадров, график времени кадра, загрузка видеопамяти, ОЗУ и процессора. Также включается и выключается по F3."),
        ["PAINEL E CONTROLES"] = ("PANEL AND CONTROLS", "PANEL Y CONTROLES", "ПАНЕЛЬ И УПРАВЛЕНИЕ"),
        ["Canto do painel"] = ("Panel corner", "Esquina del panel", "Угол панели"),
        ["Em cima à direita deixa livres os textos de missão, que ficam à esquerda."] = ("Top right keeps the mission text, on the left, clear.", "Arriba a la derecha deja libres los textos de misión, que están a la izquierda.", "Справа сверху не закрывает текст заданий, который слева."),
        ["Em cima à direita"] = ("Top right", "Arriba a la derecha", "Справа сверху"),
        ["Em cima à esquerda"] = ("Top left", "Arriba a la izquierda", "Слева сверху"),
        ["Embaixo à direita"] = ("Bottom right", "Abajo a la derecha", "Справа снизу"),
        ["Embaixo à esquerda"] = ("Bottom left", "Abajo a la izquierda", "Слева снизу"),
        ["Inverter o mouse (eixo Y)"] = ("Invert mouse (Y axis)", "Invertir el ratón (eje Y)", "Инвертировать мышь (ось Y)"),
        ["Para cima olha para baixo. No jogo, F2 ou ~ liga e desliga o mouse na câmera."] = ("Moving up looks down. In game, F2 or ~ toggles mouse-look.", "Hacia arriba mira hacia abajo. En el juego, F2 o ~ activa y desactiva el ratón en la cámara.", "Движение вверх — взгляд вниз. В игре F2 или ~ включает и выключает обзор мышью."),
        ["Sim"] = ("Yes", "Sí", "Да"),
        ["Memória do console em arquivo"] = ("Console memory in a file", "Memoria de la consola en archivo", "Память консоли в файле"),
        ["Ligado gasta bem menos memória do Windows em PCs com 16 GB de RAM. Evite em SSD SATA lento ou HD."] = ("On uses much less Windows memory on PCs with 16 GB of RAM. Avoid on a slow SATA SSD or HDD.", "Activado gasta mucha menos memoria de Windows en PCs con 16 GB de RAM. Evítalo en SSD SATA lento o disco duro.", "Включено — гораздо меньше памяти Windows на ПК с 16 ГБ ОЗУ. Не используйте на медленном SATA SSD или HDD."),
        ["AVANÇADO (DESEMPENHO)"] = ("ADVANCED (PERFORMANCE)", "AVANZADO (RENDIMIENTO)", "ДОПОЛНИТЕЛЬНО (ПРОИЗВОДИТЕЛЬНОСТЬ)"),
        ["Processos montando shaders"] = ("Shader build workers", "Procesos montando shaders", "Процессов сборки шейдеров"),
        ["4 é o equilíbrio em processador de 6 núcleos. Em vez de baixar, prefira pré-compilar os shaders."] = ("4 is the balance on a 6-core CPU. Instead of lowering it, precompile the shaders.", "4 es el equilibrio en un procesador de 6 núcleos. En vez de bajarlo, mejor precompila los shaders.", "4 — оптимально для 6-ядерного процессора. Вместо уменьшения лучше предкомпилируйте шейдеры."),
        ["Threads de tradução"] = ("Translation threads", "Hilos de traducción", "Потоков трансляции"),
        ["4 é o padrão em 6 núcleos. 6 pode dar mais FPS em 6 núcleos/12 threads ou 8 núcleos para cima."] = ("4 is the default on 6 cores. 6 may give more FPS on 6 cores/12 threads or 8+ cores.", "4 es el valor por defecto en 6 núcleos. 6 puede dar más FPS en 6 núcleos/12 hilos u 8 núcleos o más.", "4 — по умолчанию для 6 ядер. 6 может дать больше FPS на 6 ядрах/12 потоках или от 8 ядер."),
        ["Divisão do trabalho entre threads"] = ("Work split across threads", "División del trabajo entre hilos", "Разделение работы между потоками"),
        ["16 é o padrão; o Modo seguro usa 12."] = ("16 is the default; Safe mode uses 12.", "16 es el valor por defecto; el modo seguro usa 12.", "16 — по умолчанию; безопасный режим использует 12."),
        ["Quadros enviados à frente"] = ("Frames submitted ahead", "Fotogramas enviados por adelantado", "Кадров отправлено заранее"),
        ["2 rende mais; 1 usa menos vídeo e tem menos atraso."] = ("2 gives more throughput; 1 uses less VRAM and has less latency.", "2 rinde más; 1 usa menos vídeo y tiene menos retraso.", "2 — выше производительность; 1 — меньше видеопамяти и задержка."),
        ["Ajudantes com prioridade baixa"] = ("Low-priority helpers", "Ayudantes con prioridad baja", "Вспомогательные потоки с низким приоритетом"),
        ["Deixa o desenho do jogo na frente. Recomendado em 6 núcleos."] = ("Keeps the game's rendering first. Recommended on 6 cores.", "Deja el dibujo del juego por delante. Recomendado en 6 núcleos.", "Отрисовка игры в приоритете. Рекомендуется для 6 ядер."),
        ["Atalho de descritores"] = ("Descriptor shortcut", "Atajo de descriptores", "Быстрые дескрипторы"),
        ["Economiza bastante processador na cidade cheia. Desligue só para investigar problema."] = ("Saves a lot of CPU in the busy city. Turn off only to troubleshoot.", "Ahorra bastante procesador en la ciudad llena. Desactívalo solo para investigar problemas.", "Сильно экономит процессор в людном городе. Выключайте только для поиска проблем."),
        ["Reconferir descritores"] = ("Recheck descriptors", "Revisar descriptores", "Перепроверять дескрипторы"),
        ["Desligado economiza processador (faz parte do Máximo FPS)."] = ("Off saves CPU (part of Max FPS).", "Desactivado ahorra procesador (es parte de Máximo FPS).", "Выключено — экономит процессор (часть «Максимум FPS»)."),
        ["EXPERIMENTAL"] = ("EXPERIMENTAL", "EXPERIMENTAL", "ЭКСПЕРИМЕНТАЛЬНОЕ"),
        ["Espera por shader a cada quadro"] = ("Per-frame shader wait", "Espera por shader en cada fotograma", "Ожидание шейдера в каждом кадре"),
        ["Quanto o quadro espera um shader que ainda não ficou pronto antes de pular o desenho. Com 16 ou 24 ms, pré-compile antes."] = ("How long a frame waits for a shader that isn't ready before skipping the draw. With 16 or 24 ms, precompile first.", "Cuánto espera el fotograma a un shader que aún no está listo antes de saltar el dibujo. Con 16 o 24 ms, precompila antes.", "Сколько кадр ждёт неготовый шейдер, прежде чем пропустить отрисовку. При 16 или 24 мс сначала предкомпилируйте."),
        ["Núcleo só para enviar os quadros"] = ("Dedicated core for presenting", "Núcleo solo para enviar los fotogramas", "Отдельное ядро для вывода кадров"),
        ["Prende a thread que envia os quadros num núcleo só dela."] = ("Pins the thread that presents frames to its own core.", "Fija el hilo que envía los fotogramas en un núcleo solo para él.", "Закрепляет поток вывода кадров на отдельном ядре."),
        ["CBV experimental"] = ("Experimental CBV", "CBV experimental", "Экспериментальный CBV"),
        ["Pode dar mais FPS em algumas cenas. Se sumir algo da tela ou o jogo fechar, desligue."] = ("Can give more FPS in some scenes. If something disappears or the game crashes, turn it off.", "Puede dar más FPS en algunas escenas. Si algo desaparece o el juego se cierra, desactívalo.", "Может дать больше FPS в некоторых сценах. Если что-то пропадает или игра вылетает — выключите."),
        ["Padrão do perfil"] = ("Profile default", "Por defecto del perfil", "Как в профиле"),
    };
}
