// O visual do LRafa Menu (o mod menu do Launcher do Rafa), feito a partir do menu do Z-ROX (GPL-3.0):
// desenha uma `zrox::menu::View`. O Z-ROX chama `root.zrox_set(...)` quando a tela muda e `root.zrox_hide()`
// quando o menu fecha; o jogo desenha o filme a cada quadro.
//
// O idioma vem no começo do título da página: "\u0001pt\u0001Jogador" (pt, en, es, ru): os textos fixos daqui
// (MENU PRINCIPAL, BUSCA, LIGADO...) seguem o idioma do LRafa Menu, que segue o do Launcher do Rafa.
// A fonte leva o cirílico (U+0400-U+04FF), para o russo.
//
// Compilar: ./build.sh (precisa do Haxe 4); o menu.gfx gerado vai no repositório. Prévia com dados de exemplo:
// ./build.sh -D zrox_preview_main (ou _spawn) e abra o menu.swf num player de SWF.

import flash.display.Loader;
import flash.display.Shape;
import flash.display.Sprite;
import flash.text.Font;
import flash.text.TextField;
import flash.text.TextFieldAutoSize;
import flash.text.TextFormat;
import flash.text.TextFormatAlign;
import flash.events.Event;
import flash.net.URLRequest;

@:font("DejaVuSans.ttf", "\u0020-\u007E\u00A0-\u00FF\u0400-\u04FF\u2013\u2014\u2022\u2026\u203A\u2605\u2606")
class MenuFont extends Font {}

@:font("DejaVuSans-Bold.ttf", "\u0020-\u007E\u00A0-\u00FF\u0400-\u04FF\u2013\u2014\u2022\u2026\u203A\u2605\u2606")
class MenuFontBold extends Font {}

class MenuView extends Sprite {
	// Z-ROX: a clean GTA-style mod menu. Stage pixels (the stage is 1920x1080).
	static inline var X = 72.0;
	static inline var Y = 72.0;
	static inline var W = 460.0;
	static inline var BANNER_H = 96.0;
	static inline var ACCENT_H = 4.0;
	static inline var SUB_H = 36.0;
	static inline var ROW_H = 36.0;
	static inline var FOOT_H = 26.0;
	static inline var PAD = 14.0;
	static inline var MAX_ROWS = 10;
	/** The whole menu is drawn at this size, growing from its top-left corner. */
	public static inline var SCALE = 1.5;

	static inline var NAME = "LRAFA MENU";
	// as cores do Launcher do Rafa: rosa para laranja
	static inline var BANNER_TOP = 0xFF2A6D;
	static inline var BANNER_BOTTOM = 0xFF8A3D;
	static inline var ACCENT = 0xFF4F7B;
	static inline var ACCENT_DARK = 0xB8123F;
	static inline var GOLD = 0xFFD45C;
	static inline var PANEL = 0x000000;
	static inline var PANEL_ALPHA = 0.82;
	static inline var HIGHLIGHT = 0xF2F2F2;
	static inline var TEXT = 0xF2F2F2;
	static inline var TEXT_DIM = 0x9A9A9A;
	static inline var TEXT_DARK = 0x0C0C0C;

	var bg:Shape;
	var title:TextField;
	var tag:TextField;
	var sub:TextField;
	var counter:TextField;
	var labels:Array<TextField> = [];
	var details:Array<TextField> = [];
	var footer:TextField;
	var description:TextField;
	var regular:String;
	var bold:String;
	var lang:String = "pt";

	/** Os textos fixos do menu, no idioma do LRafa Menu. */
	function tr(key:String):String {
		var t:Dynamic = switch (lang) {
			case "en": {main: "MAIN MENU", search: "SEARCH", on: "ON", off: "OFF", none: "No matches", tag: "LAUNCHER DO RAFA  ·  MOD MENU"};
			case "es": {main: "MENÚ PRINCIPAL", search: "BUSCAR", on: "SÍ", off: "NO", none: "Sin resultados", tag: "LAUNCHER DO RAFA  ·  MOD MENÚ"};
			case "ru": {main: "ГЛАВНОЕ МЕНЮ", search: "ПОИСК", on: "ВКЛ", off: "ВЫКЛ", none: "Ничего не найдено", tag: "LAUNCHER DO RAFA  ·  МОД-МЕНЮ"};
			default: {main: "MENU PRINCIPAL", search: "BUSCA", on: "LIGADO", off: "DESLIGADO", none: "Nada encontrado", tag: "LAUNCHER DO RAFA  ·  MOD MENU"};
		}
		return Reflect.field(t, key);
	}

	/** Os textos fixos da caixa de texto do Z-ROX (o nome de um lugar salvo), no idioma do menu. */
	function fixed(s:String):String {
		if (lang == "en" || s == null) return s;
		var i = ["Cancel", "Enter accepts", "Escape cancels"].indexOf(s);
		if (i < 0) return s;
		var t = switch (lang) {
			case "es": ["Cancelar", "Enter confirma", "Esc cancela"];
			case "ru": ["Отмена", "Enter — подтвердить", "Esc — отмена"];
			default: ["Cancelar", "Enter confirma", "Esc cancela"];
		}
		return t[i];
	}

	/** O título sem a marca de idioma ("\u0001pt\u0001Jogador" -> "Jogador"), guardando o idioma. */
	function strip(titleText:String):String {
		if (titleText == null) return "";
		if (titleText.length > 4 && titleText.charCodeAt(0) == 1 && titleText.charCodeAt(3) == 1) {
			lang = titleText.substr(1, 2);
			return titleText.substr(4);
		}
		return titleText;
	}

	public function new() {
		super();
		Font.registerFont(MenuFont);
		Font.registerFont(MenuFontBold);
		regular = new MenuFont().fontName;
		bold = new MenuFontBold().fontName;
		bg = new Shape();
		addChild(bg);
		title = text(bold, 46, TEXT, TextFormatAlign.CENTER);
		tag = text(bold, 12, 0xFFF4E0, TextFormatAlign.CENTER);
		sub = text(bold, 16, ACCENT, TextFormatAlign.LEFT);
		counter = text(regular, 16, TEXT_DIM, TextFormatAlign.RIGHT);
		for (i in 0...MAX_ROWS) {
			labels.push(text(regular, 19, TEXT, TextFormatAlign.LEFT));
			details.push(text(bold, 16, TEXT, TextFormatAlign.RIGHT));
		}
		footer = text(regular, 13, TEXT_DIM, TextFormatAlign.CENTER);
		description = text(regular, 16, TEXT, TextFormatAlign.LEFT);
		description.wordWrap = true;
		description.multiline = true;
		scaleX = scaleY = SCALE;
		x = X * (1 - SCALE);
		y = Y * (1 - SCALE);
		visible = false;
	}

	function text(font:String, size:Int, color:Int, align:TextFormatAlign):TextField {
		var t = new TextField();
		t.embedFonts = true;
		t.selectable = false;
		t.defaultTextFormat = new TextFormat(font, size, color, null, null, null, null, null, align);
		addChild(t);
		return t;
	}

	function place(t:TextField, x:Float, y:Float, w:Float, h:Float, s:String, ?color:Int) {
		t.x = x;
		t.y = y;
		t.width = w;
		t.height = h;
		t.text = s;
		if (color != null) t.textColor = color;
	}

	function rect(x:Float, y:Float, w:Float, h:Float, color:Int, alpha:Float) {
		bg.graphics.beginFill(color, alpha);
		bg.graphics.drawRect(x, y, w, h);
		bg.graphics.endFill();
	}

	function hgradient(x:Float, y:Float, w:Float, h:Float, left:Int, right:Int) {
		var m = new flash.geom.Matrix();
		m.createGradientBox(w, h, 0, x, y);
		bg.graphics.beginGradientFill(flash.display.GradientType.LINEAR, [left, right], [1.0, 1.0], [0, 255], m);
		bg.graphics.drawRect(x, y, w, h);
		bg.graphics.endFill();
	}

	function vgradient(x:Float, y:Float, w:Float, h:Float, top:Int, bottom:Int) {
		var m = new flash.geom.Matrix();
		m.createGradientBox(w, h, Math.PI / 2, x, y);
		bg.graphics.beginGradientFill(flash.display.GradientType.LINEAR, [top, bottom], [1.0, 1.0], [0, 255], m);
		bg.graphics.drawRect(x, y, w, h);
		bg.graphics.endFill();
	}

	/**
	 * Shows the menu.
	 * - `rows`: one row per line; each line is `kind \t label \t detail`, kind being `a` (action),
	 *   `s` (submenu), `0` / `1` (toggle off / on).
	 * - `highlighted`: index into `rows`, or -1.
	 * - `search`: the search text, or null for a page without a search field.
	 */
	@:keep public function zrox_set(titleText:String, search:String, counterText:String, rows:String, highlighted:Int,
			descriptionText:String):Bool {
		bg.graphics.clear();
		var y = Y;

		titleText = strip(titleText);
		// Faixa: o nome no degradê rosa-laranja do launcher, uma linha dourada embaixo.
		hgradient(X, y, W, BANNER_H, BANNER_TOP, BANNER_BOTTOM);
		rect(X, y, W, BANNER_H, 0x000000, 0.18);
		place(title, X, y + 14, W, 60, NAME);
		place(tag, X, y + BANNER_H - 24, W, 20, tr("tag"));
		y += BANNER_H;
		rect(X, y, W, ACCENT_H, GOLD, 1.0);
		y += ACCENT_H;

		// Page bar: the page's name (or the search), the position on the right.
		rect(X, y, W, SUB_H, PANEL, 0.95);
		var page = titleText == "" || titleText == "Z-ROX" || titleText == "LRafa Menu" ? tr("main") : titleText.toUpperCase();
		var subText = search == null ? page : tr("search") + ": " + search.toUpperCase() + "_";
		place(sub, X + PAD, y + 8, W - 2 * PAD - 90, SUB_H, subText);
		place(counter, X + W - PAD - 90, y + 8, 90, SUB_H, counterText);
		y += SUB_H;
		rect(X, y, W, 1, 0x2A2A2A, 1.0);
		y += 1;

		var lines = rows == null || rows == "" ? [] : rows.split("\n");
		for (i in 0...MAX_ROWS) {
			var on = i < lines.length;
			labels[i].visible = on;
			details[i].visible = on;
			if (!on) continue;
			var f = lines[i].split("\t");
			var kind = f[0];
			var hi = i == highlighted;
			var color = hi ? TEXT_DARK : TEXT;
			if (hi) {
				rect(X, y, W, ROW_H, HIGHLIGHT, 1.0);
				rect(X, y, 4, ROW_H, ACCENT, 1.0);
			} else {
				rect(X, y, W, ROW_H, PANEL, PANEL_ALPHA);
			}
			var right = "";
			var rightColor = color;
			switch (kind) {
				case "s":
					right = "›";
				case "1":
					right = tr("on");
					rightColor = hi ? ACCENT_DARK : ACCENT;
				case "0":
					right = tr("off");
					rightColor = hi ? 0x666666 : TEXT_DIM;
				default:
					right = f.length > 2 ? f[2] : "";
					if (!hi) rightColor = TEXT_DIM;
			}
			place(labels[i], X + PAD + 2, y + 6, W - 2 * PAD - 150, ROW_H, f.length > 1 ? fixed(f[1]) : "", color);
			place(details[i], X + W - PAD - 190, y + 8, 190, ROW_H, right, rightColor);
			y += ROW_H;
		}
		if (lines.length == 0) {
			rect(X, y, W, ROW_H, PANEL, PANEL_ALPHA);
			labels[0].visible = true;
			place(labels[0], X + PAD + 2, y + 6, W - 2 * PAD, ROW_H, tr("none"), TEXT_DIM);
			y += ROW_H;
		}

		// Footer: a slim bar that closes the list.
		rect(X, y, W, 1, 0x2A2A2A, 1.0);
		y += 1;
		rect(X, y, W, FOOT_H, PANEL, 0.95);
		place(footer, X, y + 4, W, FOOT_H, "LRAFA MENU  ·  " + (counterText == null ? "" : counterText));
		y += FOOT_H;

		var hasDescription = descriptionText != null && descriptionText != "";
		description.visible = hasDescription;
		if (hasDescription) {
			y += 6;
			rect(X, y, W, 3, GOLD, 1.0);
			place(description, X + PAD, y + 10, W - 2 * PAD, 60, fixed(descriptionText));
			description.autoSize = TextFieldAutoSize.LEFT;
			rect(X, y + 3, W, description.height + 16, PANEL, PANEL_ALPHA);
		}
		visible = true;
		return true;
	}

	@:keep public function zrox_hide():Bool {
		visible = false;
		return true;
	}
}

/**
 * Images a mod shows on screen (game textures, by `img://<dictionary key>/<texture hash>`), on a
 * layer under the menu. Z-ROX calls `root.zrox_images(spec)` with the whole set whenever it
 * changes: one image per line, `url \t x \t y \t width \t height` in stage pixels (1920x1080).
 */
class ImageLayer extends Sprite {
	var shown:Map<String, Loader> = new Map();

	public function new() {
		super();
	}

	@:keep public function zrox_images(spec:String):Bool {
		var keep = new Map<String, Bool>();
		var lines = spec == null || spec == "" ? [] : spec.split("\n");
		for (line in lines) {
			var f = line.split("\t");
			if (f.length < 5) continue;
			var key = line;
			keep.set(key, true);
			if (shown.exists(key)) continue;
			var l = new Loader();
			l.x = Std.parseFloat(f[1]);
			l.y = Std.parseFloat(f[2]);
			var w = Std.parseFloat(f[3]), h = Std.parseFloat(f[4]);
			l.contentLoaderInfo.addEventListener(Event.COMPLETE, function(_) {
				l.width = w;
				l.height = h;
			});
			l.load(new URLRequest(f[0]));
			addChild(l);
			shown.set(key, l);
		}
		for (key in [for (k in shown.keys()) k]) {
			if (!keep.exists(key)) {
				var l = shown.get(key);
				removeChild(l);
				l.unload();
				shown.remove(key);
			}
		}
		return true;
	}
}

/** Entry point: the movie's root is Haxe's boot clip, so the menu is added to it. */
class Menu {
	static function main() {
		// The movie's root is Haxe's boot clip: put the menu on it and publish the two entry points
		// there, as `root.zrox_set` / `root.zrox_hide` (fields MenuBuild adds to it).
		var m = new MenuView();
		var images = new ImageLayer();
		var root:Dynamic = flash.Lib.current;
		root.addChild(images);
		root.addChild(m);
		root.zrox_images = images.zrox_images;
		root.zrox_set = m.zrox_set;
		root.zrox_hide = m.zrox_hide;
		#if zrox_preview_images
		images.zrox_images("https://example.org/x.png\t100\t100\t256\t256");
		#end
		#if zrox_preview_main
		m.zrox_set("\u0001pt\u0001LRafa Menu", null, "1/3", "s\tCriar veículo\t\n1\tInvencível\t\n0\tModo Deus\t", 0, "Escolha um veículo para aparecer do seu lado.");
		#elseif zrox_preview_ru
		m.zrox_set("\u0001ru\u0001Игрок", null, "1/2", "a\tВылечить\t\n1\tБессмертие\t", 1, "Вы не получаете урона.");
		#elseif zrox_preview_spawn
		m.zrox_set("\u0001pt\u0001Criar veículo", "ban", "2/4",
			"a\tBanshee\tBravado\na\tBanshee 900R\tBravado\na\tBanshee GTS\tBravado\na\tBandito\tBF", 1, "");
		#end
	}
}
