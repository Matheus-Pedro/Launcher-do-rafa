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
            if (node is TextBlock tb && tb.Text is { Length: > 0 } text) tb.Text = T(text);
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
    };
}
