import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { useEffect, useRef, useState } from 'react';
import { getApiBaseUrl, getCurrentAccessToken } from '../api/client';
import type { OrderPaymentStatus, OrderStatus } from '../types/api';

export type RealtimeStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

export interface OrderRealtimeEventDto {
  orderId: string;
  tenantId: string;
  branchId: string;
  orderNumber: string;
  tableNumber: string;
  status: OrderStatus;
  paymentStatus: OrderPaymentStatus;
  totalAmount: number;
  placedAtUtc: string;
  changedAtUtc: string;
}

export function useBranchOrderHub(params: {
  tenantId: string;
  branchId: string;
  enabled: boolean;
  onOrderEvent: (evt: OrderRealtimeEventDto) => void;
  onReconnect: () => void;
}): RealtimeStatus {
  const [status, setStatus] = useState<RealtimeStatus>('disconnected');
  const onEventRef = useRef(params.onOrderEvent);
  const onReconnectRef = useRef(params.onReconnect);
  onEventRef.current = params.onOrderEvent;
  onReconnectRef.current = params.onReconnect;

  useEffect(() => {
    if (!params.enabled || !params.tenantId || !params.branchId) {
      setStatus('disconnected');
      return;
    }

    let disposed = false;
    setStatus('connecting');

    const connection = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/orders`, {
        accessTokenFactory: () => getCurrentAccessToken() ?? '',
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000])
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('OrderCreated', (evt: OrderRealtimeEventDto) => {
      onEventRef.current(evt);
    });
    connection.on('OrderStatusChanged', (evt: OrderRealtimeEventDto) => {
      onEventRef.current(evt);
    });
    connection.on('OrderPaymentUpdated', (evt: OrderRealtimeEventDto) => {
      onEventRef.current(evt);
    });

    connection.onreconnecting(() => {
      if (!disposed) setStatus('reconnecting');
    });

    connection.onreconnected(async () => {
      if (disposed) return;
      try {
        await connection.invoke('JoinBranchGroup', params.tenantId, params.branchId);
        if (!disposed) {
          setStatus('connected');
          onReconnectRef.current();
        }
      } catch {
        if (!disposed) setStatus('disconnected');
      }
    });

    connection.onclose(() => {
      if (!disposed) setStatus('disconnected');
    });

    async function start() {
      try {
        await connection.start();
        if (disposed) return;
        await connection.invoke('JoinBranchGroup', params.tenantId, params.branchId);
        if (!disposed) setStatus('connected');
      } catch {
        if (!disposed) setStatus('disconnected');
      }
    }

    void start();

    return () => {
      disposed = true;
      if (connection.state !== HubConnectionState.Disconnected) {
        void connection.stop();
      }
    };
  }, [params.enabled, params.tenantId, params.branchId]);

  return status;
}

export function useGuestOrderHub(params: {
  sessionToken: string | null;
  onOrderEvent: (evt: OrderRealtimeEventDto) => void;
  onReconnect: () => void;
}): RealtimeStatus {
  const [status, setStatus] = useState<RealtimeStatus>('disconnected');
  const onEventRef = useRef(params.onOrderEvent);
  const onReconnectRef = useRef(params.onReconnect);
  onEventRef.current = params.onOrderEvent;
  onReconnectRef.current = params.onReconnect;

  useEffect(() => {
    if (!params.sessionToken) {
      setStatus('disconnected');
      return;
    }

    const token = params.sessionToken;
    let disposed = false;
    setStatus('connecting');

    const connection = new HubConnectionBuilder()
      .withUrl(`${getApiBaseUrl()}/hubs/orders`)
      .withAutomaticReconnect([0, 2000, 5000, 10000])
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('OrderCreated', (evt: OrderRealtimeEventDto) => onEventRef.current(evt));
    connection.on('OrderStatusChanged', (evt: OrderRealtimeEventDto) => onEventRef.current(evt));
    connection.on('OrderPaymentUpdated', (evt: OrderRealtimeEventDto) => onEventRef.current(evt));

    connection.onreconnecting(() => {
      if (!disposed) setStatus('reconnecting');
    });

    connection.onreconnected(async () => {
      if (disposed) return;
      try {
        await connection.invoke('JoinGuestSessionGroup', token);
        if (!disposed) {
          setStatus('connected');
          onReconnectRef.current();
        }
      } catch {
        if (!disposed) setStatus('disconnected');
      }
    });

    connection.onclose(() => {
      if (!disposed) setStatus('disconnected');
    });

    async function start() {
      try {
        await connection.start();
        if (disposed) return;
        await connection.invoke('JoinGuestSessionGroup', token);
        if (!disposed) setStatus('connected');
      } catch {
        if (!disposed) setStatus('disconnected');
      }
    }

    void start();

    return () => {
      disposed = true;
      if (connection.state !== HubConnectionState.Disconnected) {
        void connection.stop();
      }
    };
  }, [params.sessionToken]);

  return status;
}
