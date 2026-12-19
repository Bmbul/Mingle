import 'dart:math';

import 'package:flutter/material.dart';

import '../api.dart';
import '../profile.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/face.dart';

const _kinds = ['icon', 'color', 'frame', 'background'];
const _rarities = ['common', 'uncommon', 'rare', 'epic', 'legendary', 'mythic'];
const _rarityColors = [Color(0xFF9CA3AF), Color(0xFF3DDC97), Color(0xFF3FA9F5), Color(0xFFA78BFA), Color(0xFFFF6FB5), Color(0xFFFFD23F)];

/// The shop, as on the website: tap a thing to try it on your circle at the top; the one button below buys it,
/// puts it on or takes it off.
// shortcut: the weekly prize decks are not sold here yet; add them once their games are in the app.
class ShopScreen extends StatefulWidget {
  const ShopScreen({super.key, required this.profile});
  final Profile profile;

  @override
  State<ShopScreen> createState() => _ShopScreenState();
}

class _ShopScreenState extends State<ShopScreen> with SingleTickerProviderStateMixin {
  Map<String, dynamic>? state;
  String kind = 'icon';

  // The kinds lie side by side and follow the finger, as on the website. Only the drag and the glide after it move
  // them (not a scrolling page, which on an iPhone rested a column off), so they always come to rest on a whole kind.
  double drag = 0, width = 1;
  late final glide = AnimationController(vsync: this, duration: const Duration(milliseconds: 220))..addListener(() => moved.value = offset);

  /// Where the kinds are while sliding; only their positions follow it, the tiles are not drawn again.
  final moved = ValueNotifier<double>(0);
  double from = 0, to = 0;
  String? landing;

  double get offset => glide.isAnimating ? from + (to - from) * Curves.easeOut.transform(glide.value) : drag;

  /// Glides to [next] (the chips, or a swipe let go far enough), or back to where it was.
  void show(String next) {
    final step = (_shown.indexOf(next) - _shown.indexOf(kind)).sign;
    _glideTo(step == 0 ? 0 : -step * width, step == 0 ? null : next);
  }

  void _glideTo(double target, String? next) {
    setState(() {
      from = offset;
      to = target;
      landing = next; // its tiles are made now, once, not on every frame of the glide
    });
    glide.forward(from: 0).whenComplete(() async {
      if (!mounted) return;
      moved.value = drag = to; // stay where the glide ended
      final next = landing;
      if (next != null) await _fitScroll(_height(kind) - _height(next));
      if (!mounted) return;
      setState(() {
        if (next != null) kind = next;
        moved.value = drag = 0;
        landing = null;
      });
    });
  }

  /// The grid's width, for the heights of the kinds.
  double page = 1;

  /// Tiles about as wide as on an upright phone (three in a row there), more of them on a wide screen.
  int get cols => max(3, (page + 10) ~/ 122);
  final area = GlobalKey();

  double _height(String k) {
    final rows = max(1, (items.where((i) => i['kind'] == k).length + cols - 1) ~/ cols);
    return rows * ((page - 10 * (cols - 1)) / cols) / .82 + (rows - 1) * 10;
  }

  /// Landing on a shorter kind while scrolled down: the page first glides up so the new kind's end shows, instead of
  /// leaving you on empty space (or jumping when the page gets shorter).
  Future<void> _fitScroll(double shrink) async {
    final position = area.currentContext == null ? null : Scrollable.maybeOf(area.currentContext!)?.position;
    if (shrink <= 0 || position == null) return;
    final target = min(position.pixels, max(0.0, position.maxScrollExtent - shrink));
    if (target < position.pixels) await position.animateTo(target, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
  }

  void _dragged(DragUpdateDetails d) {
    if (glide.isAnimating) return;
    final i = _shown.indexOf(kind);
    // No kind before the first or after the last: it only gives a little there.
    final room = (d.delta.dx > 0 && i == 0) || (d.delta.dx < 0 && i == _shown.length - 1) ? .3 : 1.0;
    moved.value = drag = (drag + d.delta.dx * room).clamp(-width, width);
  }

  void _let(DragEndDetails d) {
    if (glide.isAnimating) return;
    final i = _shown.indexOf(kind), v = d.primaryVelocity ?? 0;
    final step = drag.abs() > width / 4 || v.abs() > 400 ? (drag + v / 10 < 0 ? 1 : -1) : 0;
    final next = i + step;
    if (step == 0 || next < 0 || next >= _shown.length) return _glideTo(0, null);
    _glideTo(-step * width, _shown[next]);
  }

  @override
  void dispose() {
    glide.dispose();
    moved.dispose();
    super.dispose();
  }

  Widget _grid(String k) => GridView.count(
    crossAxisCount: cols,
    shrinkWrap: true,
    physics: const NeverScrollableScrollPhysics(),
    padding: EdgeInsets.zero,
    mainAxisSpacing: 10,
    crossAxisSpacing: 10,
    childAspectRatio: .82,
    children: [for (final i in items.where((i) => i['kind'] == k)) _tile(i)],
  );

  /// The kinds that have something to sell, in order.
  List<String> get _shown => [
    for (final k in _kinds)
      if (items.any((i) => i['kind'] == k)) k,
  ];

  String? picked;
  bool busy = false, failed = false;

  Api get api => widget.profile.api;
  List<Map<String, dynamic>> get items => (state?['items'] as List? ?? const []).cast<Map<String, dynamic>>();
  Map<String, dynamic> get look => (state?['look'] as Map<String, dynamic>?) ?? const {};

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final (status, j) = await api.send('GET', '/api/shop');
      if (status != 200) throw ApiError('failed');
      _set(j as Map<String, dynamic>);
    } on ApiError {
      if (mounted) setState(() => failed = true);
    }
  }

  void _set(Map<String, dynamic> j) {
    if (!mounted) return;
    setState(() => state = j);
    widget.profile.setShop(j);
    if (!items.any((i) => i['kind'] == kind)) kind = _kinds.firstWhere((k) => items.any((i) => i['kind'] == k), orElse: () => kind);
  }

  bool _worn(Map<String, dynamic> item) => item['owned'] == true && look[item['kind']] == item['value'];

  Future<void> _buy(Map<String, dynamic> item) async {
    setState(() {
      busy = true;
      failed = false;
    });
    try {
      final (status, j) = await api.send('POST', '/api/shop/buy', {'id': item['id']});
      if (j is Map<String, dynamic>) _set(j);
      if (status == 200) await _wear(item['kind'] as String, item['id'] as String); // bought to be worn
    } on ApiError {
      failed = true;
    }
    if (mounted) setState(() => busy = false);
  }

  Future<void> _wear(String kind, String? id) async {
    setState(() {
      busy = true;
      failed = false;
    });
    try {
      final (status, j) = await api.send('PUT', '/api/shop/wear', {'kind': kind, 'id': id});
      if (status != 200) throw ApiError('failed');
      setState(() => state = {...state!, 'look': j});
      widget.profile.setLook(j as Map<String, dynamic>);
      if (id == null) picked = null;
    } on ApiError {
      failed = true;
    }
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) {
    final s = state;
    final me = widget.profile;
    final item = items.where((i) => i['id'] == picked).firstOrNull;
    final trying = {...look, if (item != null) item['kind'] as String: item['value']};
    return Screen(
      top: Row(
        children: [
          IconButton(tooltip: t('Common_Back'), icon: const Icon(Icons.arrow_back), onPressed: () => Navigator.of(context).pop()),
          Expanded(child: Text(t('Shop_Title'), style: h1)),
          if (s != null) CoinPill(coins: s['coins'] as int),
        ],
      ),
      body: s == null
          ? [gap(60), Center(child: Text((failed ? t('Online_ConnectFailed') : t('Online_Connecting')), style: mutedStyle))]
          : [
              Container(
                padding: const EdgeInsets.all(16),
                decoration: youDecoration(trying, me.username),
                child: Row(
                  children: [
                    Face(name: me.name, look: trying, size: 56, color: nameColor(me.username)),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Text(me.name, style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w800)),
                    ),
                  ],
                ),
              ),
              gap(14),
              SingleChildScrollView(
                scrollDirection: Axis.horizontal,
                child: Row(
                  children: [
                    for (final k in _shown)
                      Padding(
                        padding: const EdgeInsets.only(right: 6),
                        child: ChoiceChip(label: Text(t('Shop_$k')), selected: kind == k, onSelected: (_) => show(k)),
                      ),
                  ],
                ),
              ),
              gap(12),
              LayoutBuilder(
                builder: (context, box) {
                  width = box.maxWidth + 20; // a page and the gap to the next one
                  page = box.maxWidth;
                  final i = _shown.indexOf(kind);
                  // Each kind's tiles are made once per change of kind, and kept apart from the sliding.
                  final grids = {
                    for (final k in {if (i > 0) _shown[i - 1], kind, if (i + 1 < _shown.length) _shown[i + 1], ?landing})
                      k: RepaintBoundary(key: ValueKey(k), child: _grid(k)),
                  };
                  Widget at(String k, double x) => Positioned(
                    key: ValueKey('at-$k'),
                    left: 0,
                    right: 0,
                    top: 0,
                    child: Transform.translate(offset: Offset(x, 0), child: grids[k] ?? _grid(k)),
                  );
                  return GestureDetector(
                    onHorizontalDragUpdate: _dragged,
                    onHorizontalDragEnd: _let,
                    child: ValueListenableBuilder<double>(
                      valueListenable: moved,
                      builder: (context, x, _) {
                        // The kind coming in: the one a chip chose, else the neighbour on the side it is dragged from.
                        final ahead = x < 0 ? landing ?? (i + 1 < _shown.length ? _shown[i + 1] : null) : null;
                        final behind = x > 0 ? landing ?? (i > 0 ? _shown[i - 1] : null) : null;
                        // The kind's own height; while sliding, tall enough for the one coming in too.
                        final height = max(_height(kind), switch (ahead ?? behind) {
                          final k? => _height(k),
                          null => 0.0,
                        });
                        return ClipRect(
                          child: SizedBox(
                            key: area,
                            height: height,
                            child: Stack(
                              children: [at(kind, x), if (ahead != null) at(ahead, x + width), if (behind != null) at(behind, x - width)],
                            ),
                          ),
                        );
                      },
                    ),
                  );
                },
              ),
            ],
      foot: item == null && !failed
          ? null
          : Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                if (failed) ...[Text(t('Online_ConnectFailed'), style: mutedStyle), gap(6)],
                if (item != null) _action(item, s!['coins'] as int),
              ],
            ),
    );
  }

  Widget _action(Map<String, dynamic> item, int coins) {
    final price = item['price'] as int;
    if (item['owned'] != true) {
      final short = coins < price;
      return FilledButton(
        onPressed: busy || short ? null : () => _buy(item),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text((short ? t('Shop_NeedCoins', [short ? price - coins : price]) : t('Shop_Buy', [short ? price - coins : price]))),
            const SizedBox(width: 4),
            const Coin(),
          ],
        ),
      );
    }
    return _worn(item)
        ? OutlinedButton(onPressed: busy ? null : () => _wear(item['kind'] as String, null), child: Text(t('Shop_TakeOff')))
        : FilledButton(onPressed: busy ? null : () => _wear(item['kind'] as String, item['id'] as String), child: Text(t('Shop_Wear')));
  }

  Widget _tile(Map<String, dynamic> i) {
    final rarity = (i['rarity'] as int? ?? 0).clamp(0, _rarities.length - 1);
    final r = _rarityColors[rarity];
    final soon = i['soon'] == true;
    final on = picked == i['id'];
    final value = i['value'] as String;
    final name = widget.profile.name;
    final Widget swatch = switch (i['kind']) {
      'background' => Container(
        height: 52,
        alignment: Alignment.center,
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(14),
          color: soon ? C.surface : null,
          gradient: soon
              ? null
              : LinearGradient(begin: Alignment.topLeft, end: Alignment.bottomRight, colors: [for (final c in value.split(' ')) hex(c)]),
        ),
        child: soon
            ? const Text(
                '?',
                style: TextStyle(color: C.muted, fontWeight: FontWeight.w800, fontSize: 22),
              )
            : null,
      ),
      'icon' => Face(name: soon ? '?' : name, look: {'icon': value}, color: const Color(0xFF22222A), letterColor: C.text),
      'color' => Face(name: soon ? '?' : name, look: soon ? null : {'color': value}, color: const Color(0xFF22222A), letterColor: C.text),
      _ => Face(name: soon ? '?' : name, look: {'frame': value}, color: const Color(0xFF22222A), letterColor: C.text),
    };
    final Widget price = soon
        ? Text(t('Shop_Soon'), style: mutedStyle.copyWith(fontSize: 13))
        : _worn(i)
        ? const Text(
            '✓',
            style: TextStyle(color: C.accentText, fontWeight: FontWeight.w800),
          )
        : i['owned'] == true
        ? Text(t('Prize_Yours'), style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 14))
        : Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              const Coin(size: 14),
              const SizedBox(width: 3),
              Text('${i['price']}', style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 14)),
            ],
          );
    return Material(
      color: Color.lerp(C.surface, r, soon ? .06 : .10),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(
          color: on ? C.accent : r.withValues(alpha: soon ? .5 : 1),
          width: on ? 3 : 1,
        ),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(18),
        onTap: soon ? null : () => setState(() => picked = i['id'] as String),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(6, 8, 6, 10),
          child: Column(
            children: [
              Text(
                t('Rarity_${_rarities[rarity]}'),
                maxLines: 1,
                overflow: TextOverflow.clip,
                style: TextStyle(color: r, fontSize: 10, fontWeight: FontWeight.w800),
              ),
              const Spacer(),
              Opacity(opacity: soon ? .5 : 1, child: swatch),
              const Spacer(),
              price,
            ],
          ),
        ),
      ),
    );
  }
}
