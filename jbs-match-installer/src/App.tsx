import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import GlobalShell from './layouts/GlobalShell';
import Install from './pages/Install';

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<GlobalShell />}>
          <Route path="/" element={<Install />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}
