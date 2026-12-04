import { DirectionProvider, MantineProvider, createTheme, useDirection } from '@mantine/core';
import { DatesProvider } from '@mantine/dates';
import { ModalsProvider } from '@mantine/modals';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, RouterProvider, createBrowserRouter } from 'react-router';
import { ApiError } from './api/client';
import { useSession } from './auth/auth';
import { brand } from './config/brand';
import { AdminLayout } from './layout/AdminLayout';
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

const theme = createTheme({
  primaryColor: brand.primaryColor,
  colors: brand.colors,
  fontFamily:
    '-apple-system, BlinkMacSystemFont, "Segoe UI", "Geeza Pro", "Noto Sans Arabic", Tahoma, Roboto, sans-serif',
  defaultRadius: 'md',
});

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
      { path: 'vehicles/makes', element: <LookupPage key="makes" endpoint="/admin/vehicle-makes" titleKey="nav.makes" /> },
      { path: 'vehicles/models', element: <VehicleModelsPage /> },
      { path: 'vehicles/colors', element: <LookupPage key="colors" endpoint="/admin/vehicle-colors" titleKey="nav.colors" /> },
      { path: 'service-areas', element: <ServiceAreasPage /> },
      { path: '*', element: <Navigate to="/" replace /> },
    ],
  },
]);

/** Keeps Mantine's direction in step with the UI language (Arabic is RTL). */
function DirectionSync({ dir }: { dir: 'rtl' | 'ltr' }) {
  const { setDirection } = useDirection();
  useEffect(() => setDirection(dir), [dir, setDirection]);
  return null;
}

export default function App() {
  const { i18n } = useTranslation();
  const dir = i18n.language === 'ar' ? 'rtl' : 'ltr';

  useEffect(() => {
    document.title = `${brand.name[i18n.language === 'ar' ? 'ar' : 'en']} · ${i18n.t('app.admin')}`;
  }, [i18n, i18n.language]);

  return (
    <DirectionProvider initialDirection={dir} detectDirection={false}>
      <DirectionSync dir={dir} />
      <MantineProvider theme={theme}>
        <DatesProvider settings={{ locale: i18n.language, firstDayOfWeek: 6 }}>
          <QueryClientProvider client={queryClient}>
            <ModalsProvider>
              <Notifications position="top-center" />
              <RouterProvider router={router} />
            </ModalsProvider>
          </QueryClientProvider>
        </DatesProvider>
      </MantineProvider>
    </DirectionProvider>
  );
}
