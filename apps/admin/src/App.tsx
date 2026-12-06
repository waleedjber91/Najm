import { DirectionProvider, MantineProvider, localStorageColorSchemeManager, useDirection } from '@mantine/core';
import { DatesProvider } from '@mantine/dates';
import { ModalsProvider } from '@mantine/modals';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useEffect, useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, RouterProvider, createBrowserRouter } from 'react-router';
import { ApiError } from './api/client';
import { useSession } from './auth/auth';
import { ErrorBoundary, NotFoundPage } from './components/errors';
import { AdminLayout } from './layout/AdminLayout';
import { useBranding } from './lib/branding';
import { buildTheme, cssVariablesResolver } from './theme/theme';
import { AttendancePage } from './pages/AttendancePage';
import { AuditLogPage } from './pages/AuditLogPage';
import { BrandingPage } from './pages/BrandingPage';
import { ReportsPage } from './pages/ReportsPage';
import { AvailabilityPage } from './pages/AvailabilityPage';
import { BookingDetailPage } from './pages/BookingDetailPage';
import { BookingsPage } from './pages/BookingsPage';
import { CashPage } from './pages/CashPage';
import { ContactPage } from './pages/ContactPage';
import { CouponsPage } from './pages/CouponsPage';
import { CustomerDetailPage, CustomersPage } from './pages/CustomersPage';
import { DashboardPage } from './pages/DashboardPage';
import { EmployeeDetailPage } from './pages/EmployeeDetailPage';
import { EmployeesPage } from './pages/EmployeesPage';
import { ExtrasPage } from './pages/ExtrasPage';
import { LoginPage } from './pages/LoginPage';
import { LookupPage } from './pages/LookupPage';
import { NewBookingPage } from './pages/NewBookingPage';
import { NotificationsPage } from './pages/NotificationsPage';
import { PackagesPage } from './pages/PackagesPage';
import { RatingsPage } from './pages/RatingsPage';
import { SchedulingPage } from './pages/SchedulingPage';
import { ServiceAreasPage } from './pages/ServiceAreasPage';
import { VehicleModelsPage } from './pages/VehicleModelsPage';

/** Light/dark choice, remembered under Mantine's default key (also read by the script in index.html). */
const colorSchemeManager = localStorageColorSchemeManager({ key: 'mantine-color-scheme-value' });

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: false,
      retry: (count, error) => !(error instanceof ApiError && error.status < 500) && count < 2,
    },
  },
});

function RequireAdmin() {
  const session = useSession();
  if (!session || session.user.role !== 'Admin') {
    return <Navigate to="/login" replace />;
  }
  return <AdminLayout />;
}

const router = createBrowserRouter([
  { path: '/login', element: <LoginPage /> },
  {
    path: '/',
    element: <RequireAdmin />,
    children: [
      { index: true, element: <DashboardPage /> },
      { path: 'bookings', element: <BookingsPage /> },
      { path: 'bookings/new', element: <NewBookingPage /> },
      { path: 'bookings/:id', element: <BookingDetailPage /> },
      { path: 'customers', element: <CustomersPage /> },
      { path: 'customers/:id', element: <CustomerDetailPage /> },
      { path: 'payments', element: <CashPage /> },
      { path: 'employees', element: <EmployeesPage /> },
      { path: 'employees/:id', element: <EmployeeDetailPage /> },
      { path: 'availability', element: <AvailabilityPage /> },
      { path: 'scheduling', element: <SchedulingPage /> },
      { path: 'notifications', element: <NotificationsPage /> },
      { path: 'coupons', element: <CouponsPage /> },
      { path: 'ratings', element: <RatingsPage /> },
      { path: 'contact', element: <ContactPage /> },
      { path: 'attendance', element: <AttendancePage /> },
      { path: 'reports', element: <ReportsPage /> },
      { path: 'audit', element: <AuditLogPage /> },
      { path: 'branding', element: <BrandingPage /> },
      { path: 'catalog/packages', element: <PackagesPage /> },
      { path: 'catalog/extras', element: <ExtrasPage /> },
      {
        path: 'catalog/categories',
        element: <LookupPage key="categories" endpoint="/admin/catalog/categories" titleKey="nav.serviceCategories" />,
      },
      {
        path: 'vehicles/categories',
        element: <LookupPage key="vcat" endpoint="/admin/vehicle-categories" titleKey="nav.vehicleCategories" />,
      },
      { path: 'vehicles/makes', element: <LookupPage key="makes" endpoint="/admin/vehicle-makes" titleKey="nav.makes" logos /> },
      { path: 'vehicles/models', element: <VehicleModelsPage /> },
      { path: 'vehicles/colors', element: <LookupPage key="colors" endpoint="/admin/vehicle-colors" titleKey="nav.colors" swatches /> },
      { path: 'service-areas', element: <ServiceAreasPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]);

/** Keeps Mantine's direction in step with the UI language (Arabic is RTL). */
function DirectionSync({ dir }: { dir: 'rtl' | 'ltr' }) {
  const { setDirection } = useDirection();
  useEffect(() => setDirection(dir), [dir, setDirection]);
  return null;
}

/** Applies the server's branding (name in the tab title, main colour) to the whole site. */
function ThemedApp({ dir }: { dir: 'rtl' | 'ltr' }) {
  const { i18n } = useTranslation();
  const branding = useBranding();
  const theme = useMemo(() => buildTheme(branding.primaryColor), [branding.primaryColor]);

  useEffect(() => {
    document.title = `${branding.appName[i18n.language === 'ar' ? 'ar' : 'en']} · ${i18n.t('app.admin')}`;
  }, [branding.appName, i18n, i18n.language]);

  return (
    <MantineProvider
      theme={theme}
      defaultColorScheme="light"
      colorSchemeManager={colorSchemeManager}
      cssVariablesResolver={cssVariablesResolver}
    >
      <DatesProvider settings={{ locale: i18n.language, firstDayOfWeek: 6 }}>
        <ModalsProvider>
          <Notifications position="top-center" />
          <DirectionSync dir={dir} />
          <ErrorBoundary>
            <RouterProvider router={router} />
          </ErrorBoundary>
        </ModalsProvider>
      </DatesProvider>
    </MantineProvider>
  );
}

export default function App() {
  const { i18n } = useTranslation();
  const dir = i18n.language === 'ar' ? 'rtl' : 'ltr';

  return (
    <DirectionProvider initialDirection={dir} detectDirection={false}>
      <QueryClientProvider client={queryClient}>
        <ThemedApp dir={dir} />
      </QueryClientProvider>
    </DirectionProvider>
  );
}
