import 'package:material_ui/material_ui.dart';

/// Signals that bookings changed (new booking, cancel, …) so every tab reloads.
class BookingChanges extends ChangeNotifier {
  void changed() => notifyListeners();
}
