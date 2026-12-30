import 'package:flutter/material.dart';
import 'package:localsend_app/widget/simple/simple_ui.dart';

/// A compact value picker in the style of the desktop "简约版" settings rows:
/// the current value sits right-aligned, followed by the same triangle marker
/// every other row uses, and tapping opens the option list as a pop-up menu.
///
/// The value and the triangle are laid out here (instead of letting a
/// [DropdownButton] draw its own icon) so that all rows of a card end on the
/// same vertical line.
class CustomDropdownButton<T> extends StatelessWidget {
  final T value;
  final List<DropdownMenuItem<T>> items;
  final ValueChanged<T>? onChanged;
  final bool expanded;

  const CustomDropdownButton({
    required this.value,
    required this.items,
    this.onChanged,
    this.expanded = true,
  });

  String get _selectedLabel {
    for (final item in items) {
      if (item.value == value) {
        final child = item.child;
        if (child is Text && child.data != null) {
          return child.data!;
        }
      }
    }
    return '';
  }

  String _labelOf(DropdownMenuItem<T> item) {
    final child = item.child;
    if (child is Text && child.data != null) {
      return child.data!;
    }
    return '';
  }

  @override
  Widget build(BuildContext context) {
    return Builder(
      builder: (menuContext) {
        return InkWell(
          onTap: onChanged == null ? null : () => _open(menuContext),
          borderRadius: BorderRadius.circular(6),
          child: SimpleValueMarker(value: _selectedLabel),
        );
      },
    );
  }

  Future<void> _open(BuildContext context) async {
    final box = context.findRenderObject();
    final overlay = Overlay.of(context).context.findRenderObject();
    RelativeRect position;
    if (box is RenderBox && overlay is RenderBox) {
      final topLeft = box.localToGlobal(Offset.zero, ancestor: overlay);
      position = RelativeRect.fromLTRB(
        topLeft.dx - 110,
        topLeft.dy + box.size.height + 4,
        overlay.size.width - topLeft.dx - box.size.width,
        0,
      );
    } else {
      position = const RelativeRect.fromLTRB(16, 400, 16, 0);
    }

    final selected = await showMenu<T>(
      context: context,
      position: position,
      color: Colors.white,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
      items: items
          .map(
            (item) => PopupMenuItem<T>(
              value: item.value,
              enabled: item.enabled,
              height: 44,
              child: Text(
                _labelOf(item),
                style: SimpleText.rowTitle.copyWith(color: SimpleColors.text),
              ),
            ),
          )
          .toList(),
    );

    if (selected != null) {
      onChanged?.call(selected);
    }
  }
}
