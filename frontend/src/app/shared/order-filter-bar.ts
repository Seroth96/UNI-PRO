import { Component, input } from '@angular/core';
import { FanTypeDto } from '../models/api.models';
import { MonthSelect } from './month-select';
import { OrderFilterState } from './order-filter-state';

@Component({
  selector: 'app-order-filter-bar',
  imports: [MonthSelect],
  templateUrl: './order-filter-bar.html',
  styleUrl: './order-filter-bar.css',
})
export class OrderFilterBar {
  readonly state = input.required<OrderFilterState>();
  readonly fanTypes = input.required<readonly FanTypeDto[]>();
}
